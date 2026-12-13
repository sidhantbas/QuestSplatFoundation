# Wake the Temple

A standalone VR experience for **Meta Quest 2**. The temple was filmed on a phone and rebuilt as a
**3D Gaussian splat**. The world around it (the hill, the town and the wand) was modelled in Blender.

You answer the DJ's call, find a magic wand, fly through five golden rings and light up the town.
Then you land at the Temple of Music and drop the beat.

**Built with:** Unity 6.3 (6000.3.28f1) · URP 17.3 · OpenXR 1.19 · XR Interaction Toolkit 3.7 ·
[UnityGaussianSplatting](https://github.com/aras-p/UnityGaussianSplatting) 2.0 · COLMAP 4.2 · Brush 0.3 ·
SuperSplat · Blender 5.2 · Tripo (characters).

| | |
|---|---|
| Splats | 2.14 M after training, cut to 75–300 k for the headset |
| Frame rate | 6.6 → 38.5 FPS while flying, measured on the Quest 2 (target 72, not reached) |
| Deliverables | APK, report and films are on the [Releases](../../releases) page |

## Repository layout

```
.
├── Assets/                  Unity project content
│   ├── Scenes/              TempleV4_DJSet.unity (the game), Temple.unity, SplatTest.unity
│   ├── Scripts/             runtime C# (Journey, Village, QuestDemo) + splat analysis helpers
│   ├── Editor/              scene builders and tools (Tools menu in the Editor)
│   ├── Characters/          DJ, guide, NPCs, player rig, animations
│   ├── Splats/              trained splat PLYs (Git LFS)
│   ├── StreamingAssets/     Quest-ready splats loaded at runtime (Git LFS)
│   └── Audio, Landscape, Playground, Walkable, Structure, XR, …
├── Packages/                Unity package manifest (incl. local Tripo bridge)
├── ProjectSettings/         Unity project settings
│
├── pipeline/                phone video → 3D: the asset pipeline outside Unity
│   ├── temple/              frames → COLMAP → splat → cleaning → Quest decimation (scripts + reports)
│   ├── objects/             object-capture pipeline and test runs
│   ├── village/, props/, landscape/   Blender scenes and generators (village, wand, hill)
│   ├── playground/          site plan and planner page
│   └── replay/              one-command replay of COLMAP → Brush → Blender, with logs and PIPELINE_LOG.md
├── tools/                   standalone helpers: scene checks, audio line generation, Blender rigging
├── docs/
│   ├── SETUP.md             exact versions, Quest/Android setup, verification checklist
│   ├── DEV_LOG.md           day-by-day development log
│   ├── CONCERT_PLAN.md, LAB_CHECKLIST.md
│   ├── report/              final report (PDF + DOCX), figures, drafts
│   └── screenshots/         evidence screenshots and review renders
└── media/linkedin-video/    HyperFrames projects for the three project films (walkthrough, build film, timelapse)
```

## Open and run

1. Install Unity **6000.3.28f1** with the Android Build Support module (SDK, NDK and OpenJDK).
2. Install [Git LFS](https://git-lfs.com), then clone. The splats, models and media are stored in LFS:
   ```bash
   git lfs install
   git clone https://github.com/sidhantbas/QuestSplatFoundation.git
   ```
3. Open the folder in Unity Hub. The game scene is `Assets/Scenes/TempleV4_DJSet.unity`.
4. In the Editor, use the XR Device Simulator. On a headset, build for Android with **Multi-Pass** rendering
   (the splat renderer needs it). Full details are in [docs/SETUP.md](docs/SETUP.md).

## Rebuild the assets

The heavy source data (phone video, frames, COLMAP databases, training runs) stays outside the repo in
`~/SplatData`. The scripts that turn it into the splats in `Assets/` live in [`pipeline/`](pipeline/README.md).

To replay the reconstruction and re-render the build film:

```bash
SPLAT_DATA=~/SplatData/temple REPLAY_DIR=/tmp/temple_replay pipeline/replay/replay_all.sh
```

Each step, its exact command and the numbers it produced are written down in
[pipeline/replay/PIPELINE_LOG.md](pipeline/replay/PIPELINE_LOG.md).

## Films

The three short films are in `media/linkedin-video/`. They are built with
HyperFrames, with one folder per film. The rendered MP4s are attached to the Release.

```bash
cd media/linkedin-video/walkthrough && python3 build_scenes.py && npx hyperframes render -o out.mp4
```

## Credits

- **3D Gaussian Splatting:** Kerbl et al., 2023.
- **Unity splat renderer:** Aras Pranckevičius.
- **Temple:** captured on location (Temple of Music, San Francisco).
- **Characters:** generated with Tripo and rigged in Blender.
- **Course:** EEEM067 coursework, 2026.
