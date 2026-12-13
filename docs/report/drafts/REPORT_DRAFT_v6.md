# Wake the Temple

## 1. Application Overview

Wake the Temple is a first-person virtual reality experience designed for the standalone Meta Quest headset.

The experience takes place in an isolated environment that includes a green hillside, a small town, and the Temple of Music from San Francisco situated on the hilltop, where the event commences. Players are guided by the DJ's voice, locate a magic wand, and ascend to the temple to initiate the gameplay loop and spatial decision-making. The core gameplay loop consists of responding to the DJ's call, retrieving the wand, flying to the temple, and commencing the party. The DJ's voice and temple music serve as navigational cues, increasing in volume as players approach. During flight, players independently select routes based on five golden rings positioned along the path. Passing through each ring illuminates a corresponding section of the town, while uncollected rings remain dark, providing immediate feedback on player decisions. Upon arrival at the temple, the DJ assigns a score, and activating the 'Drop the Beat' button illuminates the entire town and initiates the party sequence.

**Technical architecture and scope.** The application was developed in Unity 6 using the Universal Render Pipeline (URP) and OpenXR, which enables native headset execution without reliance on a PC. The temple was captured via mobile phone footage and reconstructed using 3D Gaussian splatting, initially resulting in 2.14 million splats. This number was reduced to 75,000 splats to accommodate the headset's rendering limitations. Columns, steps, and the stage were recreated as standard 3D meshes to support collision and touch response, while Gaussian splatting was reserved for carved areas and peripheral details to maximize visual fidelity. The project scope was deliberately limited to a single scene and gameplay loop, with additional features excluded due to performance constraints. Frame rate represented the primary technical challenge; profiling and optimization increased performance from 6.6 FPS to 38.5 FPS during flight.

**Central design mechanic and academic context.** The primary mechanic is the magic wand, which serves as the principal tool for interaction, movement, and reward. Players acquire the wand, utilize it to control flight, and illuminate sections of the town through effective steering. To mitigate motion sickness, a dark vignette reduces the field of view during movement, and landings are automated, consistent with the findings of Fernandes and Feiner (2016), who demonstrated that reducing the field of view during movement decreases discomfort. The temple is rendered using 3D Gaussian Splatting (Kerbl et al., 2023), representing a recent advancement in real-world environment rendering. Rendering such scenes on a mobile headset remains an unresolved research challenge; this project explores the limitations of this technology in conjunction with relevant laboratory topics (see Section 2.5).

## 2. Design and Implementation

Each subsequent section adheres to a consistent structure: stating the objective, its significance, the method employed to achieve it, and the metrics used to evaluate success.

### 2.1 Real place

The objective was to accurately reconstruct the temple using only mobile phone footage. A manually modeled version would have required several weeks and would likely have been less realistic than a scan-based approach. The video was split into frames using ffmpeg, and COLMAP was used to determine the camera position for each frame (Schönberger and Frahm, 2016), resulting in a reconstruction of all 583 frames. Brush then trained the Gaussian splatting for 30,000 steps, producing 2.14 million splats. The splat was then refined using custom Python scripts and SuperSplat, including scene trimming, correcting a 7-degree tilt, scaling to metric, and removing 5,591 smeared splats from the stage. For deployment on the Quest, we reduced the splat count to the 75,000 most significant splats based on solidity and size, retaining 80.5% of the original splats' importance (Figure 1).

Because a splat lacks a solid surface, players could otherwise fall or fly through it. Therefore, columns, the stage, and steps were measured from the splat and reconstructed as standard 3D meshes with colliders. Each reconstructed element is labeled as observed, inferred, or verified to indicate whether it originated from the scan or was inferred. The overlap between the colliders and the scanned stone increased from 9% to 74%.

### 2.2 Guidance without menus

The objective was to ensure that players consistently understood their destination without reliance on maps or menus, as floating menus can disrupt VR immersion. The temple is prominently visible from the starting point on the hill. The DJ's voice is broadcast via the PA system, and the music is spatialized using a custom distance curve that maintains audibility up to 260 meters and increases in volume as the player approaches. A low-pass filter renders the music more muffled at a distance and clearer in proximity. Additionally, a trail of fireflies guides the player into the forest to locate the wand. In summary, auditory cues function as the primary guidance mechanism (Figure 2).

![Figure 1](Report_Figures/Fig1_splat_150k_vs_75k.png)
*Figure 1: The temple splat with 150k and 75k splats. The trimmed splat retains nearly all visible detail.*

![Figure 2](Report_Figures/Fig2_temple_visible_from_town.png)
*Figure 2: The temple is visible on top of the hill; that's the objective.*

### 2.3 Comfort

The goal was to design a flight experience that conveyed freedom while minimizing cybersickness. Cybersickness arises when visual motion cues conflict with the vestibular system (LaViola, 2000), posing a significant challenge in flight simulators. Rather than relying on a single comprehensive solution, multiple incremental adjustments were implemented. The head camera does not independently rotate on tilt and roll axes. The wand, hand movements, audio, and haptic cues provide banking feedback. A dark vignette is applied to the field of view at higher speeds, following the approach of Fernandes and Feiner (2016). Takeoffs utilize snap turns rather than smooth rotations; the player remains at least 2.2 meters above ground, and landings on the plaza are automated and gentle (Figure 3).

![Figure 3](Report_Figures/Fig3_wand_flight_rings.png)
*Figure 3: Flying with the wand towards the golden rings, temple ahead.*

### 2.4 Visible reward

The objective was to ensure player skill was visibly represented in the environment, not solely through numerical scores. Visual feedback is more engaging and meaningful than abstract point systems. The town beneath the temple was constructed using real OpenStreetMap street data, including an industrial mill and a high street, and divided into five sections, each corresponding to a golden ring. The town comprises 67 distinct parts and 13 street lamps. When a ring is successfully navigated, its associated section illuminates; otherwise, it remains dark. At the finale, pressing the "Drop the Beat" button initiates a countdown, illuminates the entire town, triggers confetti, and displays an end card summarizing rings collected, the percentage of the town illuminated, and the time taken (Figure 4).

![Figure 4a](Report_Figures/Fig4a_ring_lights_town.png)
![Figure 4b](Report_Figures/Fig4b_finale_confetti.png)
*Figure 4: (a) A ring message as part of the town lights up below. (b) Confetti at the finale.*

### 2.5 Lab-topic integration

| Lab topic | Where it appears in the game |
|---|---|
| Scripting and procedural content | Editor scripts that build the flight path, characters, town and DJ stage; a beat clock that keeps the dancers in time; the splat-cleaning scripts |
| User interface | World-space start screen, subtitles that follow the view, ring messages, end card, FPS display, quality presets, volume control |
| Rendering and materials | Gaussian splats on mobile VR, a hybrid of meshes and splats, quality presets (splat size, color detail, render scale, foveation), festival lights that switch on |
| Interaction and physics | Grabbing the wand, a physical button pressed by the hand, flight that slides along walls and roofs instead of stopping abruptly, a wand with spring "weight", vibration feedback |
| Locomotion | Walking with snap turns, guided wand flight inside a corridor, free flight after the finale, comfort vignette, no camera roll |
| Spatial audio | 3D PA speakers with a 260 m distance curve and low-pass filter, whooshes when the player passes by the objects, DJ voice lines, music swell at the finale |

*Table 1: How the lab topics appear in the game.*

### 2.6 Testing and performance

Performance was evaluated on the Quest 2 using an automated benchmark, with the headset positioned on a desk to avoid prolonged wear during testing. Frame rate data were extracted from the headset's performance logs. Table 2 presents the impact of each modification on performance.

| Build | Change | Flight FPS | Plaza FPS |
|---|---|---|---|
| v8 | Starting point (test camera that draws the scene twice) | 6.6 | 6.4 |
| v8.1 | Removing test camera | 16.5 | 16.4 |
| v8.2 | Lighter quality preset, 150,000 splats | 29.7 | 32.0 |
| v8.6 | 75,000 splats, settings saved per version | 38.5 | 43.4 |

*Table 2: Frame rate on the Quest 2 after each fix. The target is 72 FPS.*

![Figure 5](Report_Figures/Fig6_fps_chart.png)
*Figure 5: Frame rate after each fix (from Table 2). The views improved by about a factor of six but remained well below the 72 FPS target.*

## 3. Design Decisions and User Experience

This section outlines the decisions made, the alternatives considered, and the resulting impact on player experience.

**a) One-button start.** The chosen approach was a brief walkthrough in which the title instructs the player to press the A button, with subsequent instructions integrated into the narrative. We excluded a standard menu or controls screen, as it was deemed unnecessarily complex for new VR users. The experience begins immediately when the player presses A.

**b) The wand as controller.** The magic wand served as the primary controller, with the trigger regulating speed and the wand's orientation determining flight direction. The game did not implement conventional thumbstick-based locomotion (Boletsis and Cedergren, 2019). Hand-based control aligns with the magic wand theme and enhances the sense of physicality; a slight lag behind hand movement simulates weight. Haptic feedback provides tactile cues during collisions or landings, ensuring users are aware of events without visual confirmation.

**c) Freedom is earned.** The initial flight is restricted to a guided corridor, with unrestricted flight granted only after the finale. Avoid immediate freedom of flight to let new players get familiar with wand controls in a controlled environment. The corridor ensures progression through the rings. After the finale, a prompt instructs the player, "Press A to fly freely over the town and the temple," making freedom feel like a reward. Invisible boundaries confine the player to the island area without visible barriers.

**d) Subtitles.** We added subtitles for the DJ's voice and all prompts, rather than relying solely on audio. This approach accommodates deaf or hard-of-hearing players and addresses challenges in noisy environments, such as laboratories, where audio cues may be missed. Subtitles ensure that all players receive essential information (Figure 6).

![Figure 6](Report_Figures/Fig5_dj_subtitle.png)
*Figure 6: The DJ's first call shown as a subtitle below the view.*

## 4. Development Challenges and Problem-Solving

**Flickering screen.** Early builds exhibited significant flickering, causing eye strain. The issue was traced to a leftover test camera in the scene, created by the AI assistant for taking screenshots. With two cameras active in the scene, the entire scene was rendered twice. We removed the extra camera and implemented a rule to ensure only one camera is present before each build. This resolved the flickering issue, and the frame rate increased from 6.6 to 16.5 FPS.

**Low frame rate.** Despite these improvements, we did not reach the 72 FPS target. Performance analysis showed the GPU ran at 98% utilization and took 24 ms per frame, exceeding the 13.9 ms budget. Disabling splatting allowed the plaza to reach 72 FPS, identifying splatting as the primary performance bottleneck. We reduced the splat count to 75,000 and introduced a lower-quality preset with reduced color detail. This adjustment resulted in a flight frame rate of 38.5 FPS and a plaza frame rate of 43.4 FPS (Table 2). These values remain below the target, as noted in Section 6a.

**Splats have no collisions.** Gaussian splats lack solid surfaces, allowing the player to walk or fly through the temple. We reconstructed interactive areas to provide appropriate collision. Simple meshes were aligned to the splat, utilizing 76 basic shapes instead of the original 105,000 collider triangles. This modification improved the collider fit from 9% to 74%.

**Old settings persisted.** After the update, the application still loaded the previous quality setting instead of the new default. The setting was saved under the same name across all versions. This issue is resolved; settings are now saved per version, so each new build starts with its own settings.

**An incorrect build was tested.** In one instance, the profiler displayed an outdated version of the application. The Unity build list still referenced an old scene. I updated the scene list to ensure each build now references the correct final scene.

## 5. Use of Artificial Intelligence

Claude Code (Anthropic) served as an AI coding assistant throughout the project. It generated most Unity C# scripts based on my instructions, including the flight system, wand system, rings system, and finale, and it also performed builds and conducted performance testing on the Quest 2. It also created most 3D models in Blender, such as wands, gloves, and town elements, and helped debug issues including screen flicker and low frame rate. The team handled all design decisions, headset testing, and final approval, with each change tested on the headset before committing.

We used other AI tools for minor tasks. We generated the DJ character with Tripo and then rigged it in Blender. The Gemini-generated image was used only as a mood reference for the event layout; the building remained the scanned temple. The DJ voice lines were made with the macOS text-to-speech voice "Daniel", with a PA echo added by a script. The music is "Let It Happen" by Tame Impala (2015), downloaded as an MP3 from YouTube; it is not AI-generated.

The AI assistant occasionally produced errors, so the workflow required verification. For example, the flickering screen described in Section 4 resulted from a camera the AI left in the scene, identified through tester feedback and confirmed by comparing builds. The AI also incorrectly assigned directions to the character rig's leg joints, which we detected by measuring bone positions. On one occasion, a benchmark ran while the headset was worn, causing eye strain; we ran subsequent benchmarks with the headset resting on a desk.

For this report, Claude provided structural recommendations, drafted selected paragraphs from project notes, and assisted with language editing. We then rewrote all text, retained specific facts and figures, and verified all content against build logs. We also chose the game title, "Wake the Temple," from AI-generated suggestions.

We created the Gaussian splatting using COLMAP and Brush. These are reconstruction tools that turn our phone video into 3D points, not generative AI, so the temple is based on real footage, not invented.

## 6. VR/AR Opportunities and Future Direction

**a) Open technical or design challenge.** Still, frame rate is the issue. Wake the Temple runs between 38.5 and 43.4 FPS on Quest 2, below the 72 FPS target because of sorting and drawing splats for both eyes. The rendering graphics chip is loaded by sorting and drawing of splats almost entirely. Additionally, splats have no collisions and don't react to light, so we rebuilt the solid areas as meshes. Fast, solid, and lit splats on standalone headsets is still an unsolved problem (Kerbl et al., 2023).

**b) Business or real-world opportunity.** The developed pipeline enables creating virtual reality environments from phone video footage, eliminating the need to model entire buildings manually. This approach can be applied to heritage sites and tourism, allowing remote exploration of landmarks, as well as to concerts at music venues and educational field trips for schools. For heritage sites, observed, inferred, and verified labels are essential to inform tourists which elements are authentic and which have been reconstructed.

**c) Future and research direction.** Advanced headsets with eye-tracked foveated rendering will likely approach the 72 FPS target. Additionally, implementing level-of-detail loading for splats, with fewer splats rendered at greater distances, will improve performance. The primary research question is how to automate transforming splats into meshes, with each part labeled as observed, inferred, or verified. Further research with a larger group of real players is needed to evaluate the comfort of wand-based flight, as current testing has been limited to a small, informal group.

## 7. Conclusion

Wake the Temple shows that mobile phone video alone can transform real-world environments into a virtual reality game. The temple was recreated through Gaussian splatting, with interactive solid components reconstructed as meshes, and a concise narrative was developed in which the player flies with a magic wand, illuminates the town by passing through five rings, and activates the temple at the finale. Design decisions emphasized comfort and guidance, including no menus, a vignette, restricted camera tilt, subtitles, and haptic feedback. The main challenge was achieving sufficient performance on the Quest 2; the flight frame rate improved from 6.6 to 38.5 FPS, though it did not reach the 72 FPS target. The key insight was that measurement-driven optimization outperformed speculative adjustments. With further advances in headset performance and intelligent splat loading, this pipeline could expand VR experiences to a wider range of environments.

## 8. Works Cited

**Academic sources**

Boletsis, C. and Cedergren, J.E. (2019) 'VR locomotion in the new era of virtual reality: an empirical comparison of prevalent techniques', *Advances in Human-Computer Interaction*, 2019, article 7420781. doi:10.1155/2019/7420781.

Fernandes, A.S. and Feiner, S.K. (2016) 'Combating VR sickness through subtle dynamic field-of-view modification', *2016 IEEE Symposium on 3D User Interfaces (3DUI)*, pp. 201–210. doi:10.1109/3DUI.2016.7460053.

Kerbl, B., Kopanas, G., Leimkühler, T. and Drettakis, G. (2023) '3D Gaussian Splatting for real-time radiance field rendering', *ACM Transactions on Graphics*, 42(4), article 139. doi:10.1145/3592433.

LaViola, J.J. (2000) 'A discussion of cybersickness in virtual environments', *ACM SIGCHI Bulletin*, 32(1), pp. 47–56. doi:10.1145/333329.333344.

Schönberger, J.L. and Frahm, J.-M. (2016) 'Structure-from-Motion revisited', *Proceedings of the IEEE Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 4104–4113.

Tame Impala (2015) 'Let It Happen', *Currents* [Song]. Modular Recordings.

**Software, data and tools**

Anthropic (2026) *Claude Code* [AI coding assistant]. Available at: https://claude.com/claude-code (Accessed: 10 December 2026).

Blender Foundation (2026) *Blender* [Software]. Available at: https://www.blender.org (Accessed: 10 December 2026).

Brussee, A. (2026) *Brush* [Software]. Available at: https://github.com/ArthurBrussee/brush (Accessed: 10 December 2026).

FFmpeg Developers (2026) *FFmpeg* [Software]. Available at: https://ffmpeg.org (Accessed: 10 December 2026).

Google (2026) *Gemini* [AI model]. Available at: https://gemini.google.com (Accessed: 10 December 2026).

OpenStreetMap contributors (2026) *OpenStreetMap* [Map data, ODbL]. Available at: https://www.openstreetmap.org (Accessed: 10 December 2026).

PlayCanvas (2026) *SuperSplat* [Software]. Available at: https://superspl.at (Accessed: 10 December 2026).

Pranckevičius, A. (2026) *Unity Gaussian Splatting* [Software]. Available at: https://github.com/aras-p/UnityGaussianSplatting (Accessed: 10 December 2026).

Tripo AI (2026) *Tripo* [AI 3D model generator]. Available at: https://www.tripo3d.ai (Accessed: 10 December 2026).

Unity Technologies (2026) *Unity 6* (version 6000.3.28f1) [Software]. Available at: https://unity.com (Accessed: 10 December 2026).
