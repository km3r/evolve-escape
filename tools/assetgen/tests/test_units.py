import json
import shutil
from pathlib import Path

import numpy as np
import pytest
from PIL import Image

from assetgen import config, pipeline, workflow
from assetgen.steps.audio import finish
from assetgen.steps.image import _key_cutout, make_tileable

CFG = config.load()


def test_every_workflow_fills_with_types_kept():
    for wf in config.WORKFLOW_DIR.glob("*.json"):
        t = workflow.load(wf.stem)
        params = {p: f"<{p}>" for p in t.placeholders()} | {"seed": 7, "width": 512}
        g = t.fill(params)
        text = json.dumps(g)
        assert "{{" not in text
        for node in g.values():
            for k, v in node["inputs"].items():
                if k == "seed":
                    assert v == 7 and isinstance(v, int)


def test_fill_reports_missing_params():
    with pytest.raises(KeyError, match="missing parameters"):
        workflow.load("flux3_t2i").fill({"prompt": "x"})


def test_validate_catches_unknown_nodes_and_inputs():
    graph = {"a": {"class_type": "KSampler", "inputs": {"seed": 1, "bogus": 2, "model": ["zz", 0]}},
             "b": {"class_type": "Nope", "inputs": {}}}
    info = {"KSampler": {"input": {"required": {"seed": [], "model": [], "steps": []}}}}
    problems = workflow.validate(graph, info)
    assert any("Nope" in p for p in problems)
    assert any("bogus" in p for p in problems)
    assert any("missing node 'zz'" in p for p in problems)
    assert any("'steps' not set" in p for p in problems)


def test_recipes_use_registered_steps_and_known_templates():
    from assetgen.steps import load_all
    steps = load_all()
    for name, r in CFG.recipes.items():
        for s in r["steps"]:
            assert s["use"] in steps, f"{name}: {s['use']}"
            if "prompt" in s:
                assert s["prompt"] in CFG.prompts, f"{name}: prompt {s['prompt']}"


def test_every_gpu_kind_has_a_vram_declaration():
    from assetgen.steps import load_all
    kinds = {fn.gpu for fn in load_all().values() if fn.gpu}
    assert kinds <= set(CFG["governor"]["vram_mb"])


def test_brief_rules():
    ok = {"name": "rail-gun", "class": "weapon", "recipe": "model-3d", "subject": "a rail gun"}
    pipeline.check_brief(CFG, ok)
    with pytest.raises(pipeline.BriefError, match="kebab"):
        pipeline.check_brief(CFG, {**ok, "name": "Rail_Gun"})
    with pytest.raises(pipeline.BriefError, match="banned"):
        pipeline.check_brief(CFG, {**ok, "subject": "a gun in the style of Brotato"})
    with pytest.raises(pipeline.BriefError, match="unknown class"):
        pipeline.check_brief(CFG, {**ok, "class": "spaceship"})


def test_tileable_wraps_seamlessly():
    rng = np.random.default_rng(0)
    a = np.cumsum(np.cumsum(rng.normal(size=(128, 128, 3)), 0), 1)     # smooth-ish field with hard wrap seams
    a = (a - a.min()) / (a.max() - a.min()) * 255
    before = np.abs(a[:, 0] - a[:, -1]).mean()
    t = make_tileable(a, 0.2)
    after_x = np.abs(t[:, 0] - t[:, -1]).mean()
    after_y = np.abs(t[0] - t[-1]).mean()
    inner = np.abs(t[:, 63] - t[:, 64]).mean()                        # typical neighbour difference
    assert after_x < before / 5 and after_x <= inner * 3 and after_y <= inner * 3


def test_key_cutout_removes_flat_background():
    img = Image.new("RGB", (64, 64), (200, 200, 200))
    img.paste((30, 40, 50), (20, 20, 44, 44))
    alpha = np.asarray(_key_cutout(img).getchannel("A"))
    assert alpha[0, 0] == 0 and alpha[32, 32] == 255


def test_audio_finish_trims_normalises_and_fades():
    sr = 48000
    x = np.zeros((sr, 1), np.float32)
    x[sr // 4: sr // 2, 0] = 0.25 * np.sin(np.arange(sr // 4) / 5)
    y = finish(x, sr, peak_db=-1.0, fade_ms=20)
    assert len(y) < sr * 0.3                                         # silence trimmed
    assert abs(np.abs(y).max() - 10 ** (-1 / 20)) < 0.02             # peak at -1 dBFS
    assert abs(y[-1, 0]) < 1e-6 and abs(y[0, 0]) < 1e-6              # faded ends


EXAMPLES = sorted(p for p in (config.REPO_DIR / "art-src").glob("*/*/brief.json"))


@pytest.mark.parametrize("brief_path", EXAMPLES, ids=lambda p: f"{p.parent.parent.name}/{p.parent.name}")
def test_example_briefs_dry_run(brief_path, tmp_path):
    brief, _ = pipeline.load_brief(CFG, brief_path)
    steps = [s["use"] for s in CFG.recipes[brief["recipe"]]["steps"]]
    if "mesh.decimate" in steps and not Path(CFG["blender"]).exists():
        pytest.skip("Blender not installed")
    if "image.load" in steps:
        pytest.skip("needs a source image")
    # Run in a scratch copy so tests never write into art-src.
    work = tmp_path / brief["class"] / brief["name"]
    work.mkdir(parents=True)
    shutil.copy2(brief_path, work / "brief.json")
    brief["variants"] = 1
    job = pipeline.run(CFG, brief, work / "brief.json", dry_run=True, run_id="test")
    final = sorted((job.run_dir / "final").iterdir())
    assert final, "no final outputs"
    prov = json.loads((job.run_dir / "provenance.json").read_text())
    assert prov["status"] == "ok" and sorted(prov["final"]) == [f.name for f in final]
    prefix = CFG.classes[brief["class"]]["prefix"]
    assert all(f.name.startswith(f"{prefix}_{brief['name']}") for f in final), [f.name for f in final]
    assert pipeline.ledger_row(prov).startswith(f"| {CFG.classes[brief['class']]['prefix']}_{brief['name']} |")
