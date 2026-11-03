| Label | Adapter | Resolution | Shadows | Enemies / proj (avg alive) | Avg FPS | 1% low FPS | Frame p50 / p99 ms | Main-thread CPU avg / p99 ms | Render CPU avg ms | GPU avg / p99 ms | Sim ms/tick | Upload ms/frame | Frames |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| export-dgpu-300 | Desktop GPU | 1920x1080 | on | 300 / 2000 | 1425 | 720 | 0.65 / 1.39 | 0.11 / 0.27 | 0.08 | 0.26 / 0.27 | 0.070 | 0.03 | 28493 |
| export-dgpu-2000-4k | Desktop GPU | 1920x1080 | on | 2000 / 4000 | 1185 | 781 | 0.83 / 1.28 | 0.17 / 0.52 | 0.07 | 0.45 / 0.45 | 0.347 | 0.07 | 23702 |
| export-igpu-300 | Integrated GPU | 1280x800 | on | 300 / 2000 | 185 | 180 | 5.41 / 5.56 | 0.17 / 0.44 | 0.11 | 4.66 / 4.81 | 0.074 | 0.03 | 3693 |
| export-igpu-1000 | Integrated GPU | 1280x800 | on | 1000 / 2000 | 144 | 140 | 6.94 / 7.14 | 0.22 / 0.51 | 0.11 | 6.20 / 6.39 | 0.159 | 0.04 | 2876 |
