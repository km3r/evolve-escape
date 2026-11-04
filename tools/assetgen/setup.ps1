<#
.SYNOPSIS
  Installs assetgen's runtime, one stage at a time: image (ComfyUI + FLUX 3 Klein), audio (MOSS-SoundEffect),
  mesh (Pixal3D node + weights). Idempotent: re-running skips what is already there.

.EXAMPLE
  ./setup.ps1 -Stage image -Plan     # show what would happen and how much disk it needs
  ./setup.ps1 -Stage image
  ./setup.ps1 -Stage mesh -AllowThirdPartyWheels

.NOTES
  PowerShell 7 or Windows PowerShell 5.1. Needs git, uv and Python 3.12 (all present on the dev PC).
  Installs go to config.json "runtime" (default ~/tools/evolve-assetgen); weights go to "models_dir"
  (default ~/ComfyUI-Shared/models, shared with ComfyUI Desktop, so nothing is stored twice).
  No GPU is used here: downloads and installs only. Generation itself always goes through gpushare.

  Before -Stage image: accept the FLUX 3 Image Klein license on Hugging Face
  (https://huggingface.co/black-forest-labs/flux-3-image-klein-comfy) and run `hf auth login` (or set HF_TOKEN).
#>
param(
  [Parameter(Mandatory = $true)][ValidateSet('image', 'audio', 'mesh')][string]$Stage,
  [switch]$Plan,
  [switch]$AllowThirdPartyWheels,
  [switch]$Force,
  [string]$ComfyRef = 'v0.44.0'
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path

function Expand-Cfg([string]$s, [string]$runtime) {
  return $s.Replace('{home}', $HOME).Replace('{runtime}', $runtime).Replace('\', '/')
}
$cfg = Get-Content (Join-Path $here 'config.json') -Raw | ConvertFrom-Json
$localPath = Join-Path $here 'config.local.json'
if (Test-Path $localPath) {
  $local = Get-Content $localPath -Raw | ConvertFrom-Json
  foreach ($p in 'runtime', 'models_dir') { if ($local.$p) { $cfg.$p = $local.$p } }
}
$runtime = Expand-Cfg $cfg.runtime ''
$modelsDir = Expand-Cfg $cfg.models_dir $runtime
$comfyDir = Expand-Cfg $cfg.comfyui.dir $runtime
$comfyPy = Join-Path $comfyDir '.venv/Scripts/python.exe'
$mossDir = Join-Path $runtime 'moss'
$mossPy = Join-Path $mossDir '.venv/Scripts/python.exe'

# Disk: weights (downloads.json) + environments, with a 5 GB margin.
$manifest = Get-Content (Join-Path $here 'data/downloads.json') -Raw | ConvertFrom-Json
$weightsGb = ($manifest.$Stage | Measure-Object -Property gb -Sum).Sum
$envGb = @{ image = 6; audio = 5; mesh = 1 }[$Stage]
$needGb = [math]::Ceiling($weightsGb + $envGb + 5)
$drive = (Get-Item ([System.IO.Path]::GetPathRoot($HOME))).PSDrive
$freeGb = [math]::Floor($drive.Free / 1GB)

Write-Host "assetgen setup: stage '$Stage'"
Write-Host "  runtime:  $runtime"
Write-Host "  models:   $modelsDir"
Write-Host ("  disk:     needs ~{0} GB ({1:N1} GB weights + ~{2} GB envs + 5 margin); {3} GB free on {4}:" -f $needGb, $weightsGb, $envGb, $freeGb, $drive.Name)

function Step([string]$what, [scriptblock]$do) {
  if ($Plan) { Write-Host "  [plan] $what"; return }
  Write-Host "  -> $what"
  & $do
  if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw "failed ($LASTEXITCODE): $what" }
}

if (-not $Plan -and $freeGb -lt $needGb -and -not $Force) {
  throw "Not enough disk: need ~$needGb GB, have $freeGb GB. Free space, point runtime/models_dir at another drive in config.local.json, or pass -Force."
}
New-Item -ItemType Directory -Force -Path $runtime, (Join-Path $runtime 'logs') | Out-Null

$torchIndex = 'https://download.pytorch.org/whl/cu130'

switch ($Stage) {
  'image' {
    if (-not (Test-Path (Join-Path $comfyDir 'main.py'))) {
      Step "clone ComfyUI $ComfyRef" { git clone --depth 1 --branch $ComfyRef https://github.com/comfyanonymous/ComfyUI.git $comfyDir }
    }
    if (-not (Test-Path $comfyPy)) {
      Step 'create the ComfyUI venv (Python 3.12: the Pixal3D Windows wheels are cp312)' { uv venv --python 3.12 (Join-Path $comfyDir '.venv') }
    }
    Step 'install torch 2.10 + CUDA 13.0 (Blackwell)' { uv pip install --python $comfyPy torch==2.10.0 torchvision torchaudio --index-url $torchIndex }
    Step 'install ComfyUI requirements + huggingface_hub' { uv pip install --python $comfyPy -r (Join-Path $comfyDir 'requirements.txt') 'huggingface_hub[hf_xet]' }
    # Share weights with ComfyUI Desktop: ComfyUI/models becomes a junction to models_dir.
    $modelsLink = Join-Path $comfyDir 'models'
    $item = Get-Item $modelsLink -ErrorAction SilentlyContinue
    if (-not ($item -and $item.LinkType -eq 'Junction')) {
      Step "link ComfyUI/models -> $modelsDir" {
        New-Item -ItemType Directory -Force -Path $modelsDir | Out-Null
        if (Test-Path $modelsLink) { Remove-Item -Recurse -Force $modelsLink }   # the repo's empty placeholder folders
        New-Item -ItemType Junction -Path $modelsLink -Target $modelsDir | Out-Null
      }
    }
    Step 'download FLUX 3 Image Klein (int8) + text encoder + VAE' { & $comfyPy (Join-Path $here 'scripts/fetch_models.py') image $modelsDir }
  }

  'audio' {
    $mossRepo = Join-Path $mossDir 'MOSS-TTS'
    if (-not (Test-Path $mossRepo)) {
      Step 'clone OpenMOSS/MOSS-TTS' { git clone --depth 1 https://github.com/OpenMOSS/MOSS-TTS.git $mossRepo }
    }
    if (-not (Test-Path $mossPy)) {
      Step 'create the MOSS venv (Python 3.12)' { uv venv --python 3.12 (Join-Path $mossDir '.venv') }
    }
    # Upstream's documented install (CUDA 12.8 build of its pinned torch). uv hard-links from its cache.
    Step 'install moss_soundeffect_v2 [torch-cu128]' {
      uv pip install --python $mossPy --extra-index-url https://download.pytorch.org/whl/cu128 --index-strategy unsafe-best-match -e "$(Join-Path $mossRepo 'moss_soundeffect_v2')[torch-cu128]" 'huggingface_hub[hf_xet]'
    }
    Step 'download MOSS-SoundEffect v2.0 weights (HF cache)' { & $mossPy (Join-Path $here 'scripts/fetch_models.py') audio $modelsDir }
  }

  'mesh' {
    if (-not (Test-Path $comfyPy)) {
      if (-not $Plan) { throw 'run -Stage image first (the mesh node lives in the same ComfyUI)' }
      Write-Host '  [note] needs -Stage image first (the mesh node lives in the same ComfyUI)'
    }
    $node = Join-Path $comfyDir 'custom_nodes/Pixal3D-ComfyUI'
    if (-not (Test-Path $node)) {
      Step 'clone Saganaki22/Pixal3D-ComfyUI (MIT)' { git clone --depth 1 https://github.com/Saganaki22/Pixal3D-ComfyUI.git $node }
    }
    Step 'install Pixal3D-ComfyUI requirements' { uv pip install --python $comfyPy -r (Join-Path $node 'requirements.txt') }
    # Pixal3D's CUDA extensions have no official Windows builds. The node's README points to community wheels
    # for cp312 + torch 2.10 + cu130 (Blackwell). They are third-party binaries, so they need an explicit opt-in.
    $rel = 'https://github.com/PozzettiAndrea/cuda-wheels/releases/download'
    $wheels = @(
      "$rel/flex_gemm_ap-latest/flex_gemm_ap-1.0.0%2Bcu130torch2.10-cp312-cp312-win_amd64.whl",
      "$rel/cumesh_vb-latest/cumesh_vb-1.0%2Bcu130torch2.10-cp312-cp312-win_amd64.whl",
      "$rel/o_voxel_vb_ap-latest/o_voxel_vb_ap-0.0.1%2Bcu130torch2.10-cp312-cp312-win_amd64.whl",
      "$rel/drtk-latest/drtk-0.1.0%2Bcu130torch2.10-cp312-cp312-win_amd64.whl",
      "$rel/flash_attn-latest/flash_attn-2.8.3%2Bcu130torch2.10-cp312-cp312-win_amd64.whl",
      'https://huggingface.co/drbaph/NATTEN-0.21.6-torch2100cu130-cp312-cp312-win_amd64/resolve/main/NATTEN-0.21.6%2Btorch2100cu130-cp312-cp312-win_amd64.whl'
    )
    if (-not $AllowThirdPartyWheels) {
      Write-Host '  [skip] CUDA extension wheels (third-party). Review these, then re-run with -AllowThirdPartyWheels:'
      $wheels | ForEach-Object { Write-Host "         $_" }
    } else {
      Step 'install Pixal3D CUDA extension wheels' { uv pip install --python $comfyPy --no-deps @wheels }
    }
    # The wheels go in with --no-deps (so they can't swap torch); these are their runtime deps (PyPI).
    Step 'install wheel runtime deps (triton-windows, zstandard)' { uv pip install --python $comfyPy 'triton-windows<3.7' 'zstandard==0.25.0' }
    Step 'check the Pixal3D environment' { Push-Location $node; try { & $comfyPy install.py --check } finally { Pop-Location } }
    Step 'download Pixal3D (single-view), DINOv3, MoGe-2' { & $comfyPy (Join-Path $here 'scripts/fetch_models.py') mesh $modelsDir }
  }
}
if ($Plan) { & python (Join-Path $here 'scripts/fetch_models.py') $Stage $modelsDir --plan }
Write-Host "done. Next: uv run assetgen doctor$(if ($Stage -eq 'image') { ' --live' })"
