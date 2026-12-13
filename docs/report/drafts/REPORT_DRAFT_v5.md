# Wake the Temple

## 1. Application Overview

Wake the Temple is a first-person virtual reality experience designed for the standalone Meta Quest headset.

The experience takes place in an isolated environment that includes a green hillside, a small town, and the Temple of Music from San Francisco situated on the hilltop, where the event begins. The DJ's voice guides players to find a magic wand and fly up to the temple, which starts the gameplay loop and its spatial decision-making. The core gameplay loop consists of responding to the DJ's call, retrieving the wand, flying to the temple, and starting the party. The DJ's voice and the temple music serve as navigational cues, increasing in volume as players approach. During flight, players choose their own route based on five golden rings positioned along the path. Passing through each ring illuminates a corresponding section of the town, while sections whose rings were missed remain dark, providing immediate feedback on player decisions. Upon arrival at the temple, the DJ announces a score, and pressing the "Drop the Beat" button illuminates the entire town and starts the party sequence.

**Technical architecture and scope.** The application was developed in Unity 6 using the Universal Render Pipeline (URP) and OpenXR, which allows it to run natively on the headset without a PC. The temple was captured in mobile phone footage and reconstructed using 3D Gaussian splatting, initially resulting in 2.14 million splats. This number was reduced to 75,000 splats to suit the headset's rendering limits. Columns, steps, and the stage were recreated as standard 3D meshes to support collision and touch response, while the splat was kept for carved areas and surrounding details, where visual realism matters most. The project scope was deliberately limited to a single scene and gameplay loop, with additional features left out because of performance constraints. Frame rate was the main technical challenge; profiling and optimisation increased performance from 6.6 FPS to 38.5 FPS during flight.

**Central design mechanic and academic context.** The primary mechanic is the magic wand, which serves as the main tool for interaction, movement, and reward. Players pick up the wand, use it to control flight, and light up sections of the town through good steering. In line with the findings of Fernandes and Feiner (2016), who showed that narrowing the field of view during movement reduces discomfort, a dark vignette is used to reduce motion sickness, and landings are automatic. 3D Gaussian Splatting, a recent technique for rendering real-world places, is used to render the temple (Kerbl et al., 2023). Rendering such scenes on a mobile headset remains an unresolved research challenge; this project explores the limits of this technology in combination with the relevant lab topics (see Section 2.5).

## 2. Design and Implementation

Each of the following sections uses a similar format, outlining the goal, why it matters, the approach used to achieve it, and how success was measured.

### 2.1 Real place

The objective was to reconstruct the temple accurately using only mobile phone footage. A manually modelled version would have taken several weeks and would likely have looked less realistic than a scan. The video was split into frames using ffmpeg, and COLMAP was used to determine the camera position for each frame (Schönberger and Frahm, 2016); all 583 frames were reconstructed. Brush then trained the Gaussian splat for 30,000 steps, producing 2.14 million splats. The splat was then refined using custom Python scripts and SuperSplat, including trimming the scene, correcting a 7-degree tilt, scaling it to metres, and removing 5,591 smeared splats from the stage. For deployment on the Quest, we reduced the splat to the 75,000 most significant splats based on solidity and size, retaining 80.5% of the original splat's importance (Figure 1).

Because a splat has no solid surface, players could otherwise fall or fly through it. Therefore, the columns, stage, and steps were measured from the splat and rebuilt as standard 3D meshes with colliders. Each rebuilt element is labelled as observed, inferred, or verified to show whether it came directly from the scan or was inferred. The overlap between the colliders and the scanned stone increased from 9% to 74%.

### 2.2 Guidance without menus

The objective was to ensure that players always understood where to go without relying on maps or menus, as floating menus can break VR immersion. The temple is clearly visible from the starting point on the hill (Figure 2). The DJ's voice is broadcast through the PA system, and the music is spatialised using a custom distance curve that keeps it audible up to 260 metres and makes it louder as the player approaches. A low-pass filter makes the music sound muffled at a distance and clearer up close. Additionally, a trail of fireflies guides the player into the forest to find the wand. In summary, sound is the primary guidance mechanism.

![Figure 1](Report_Figures/Fig1_splat_150k_vs_75k.png)
*Figure 1: The temple splat with 150,000 and 75,000 splats. The trimmed splat retains nearly all visible detail.*

![Figure 2](Report_Figures/Fig2_temple_visible_from_town.png)
*Figure 2: The temple is visible on top of the hill, providing the goal.*

### 2.3 Comfortable flight

The goal was to design a flight experience that feels free while minimising cybersickness. Cybersickness arises when visual motion conflicts with what the vestibular system senses (LaViola, 2000), which was the main risk for a flying game. Rather than relying on a single solution, several small adjustments were made. The head camera never rotates independently on the tilt and roll axes; instead, the wand, hand movements, audio, and haptic cues show banking. A dark vignette narrows the field of view at higher speeds, following the approach of Fernandes and Feiner (2016). Turning during take-off uses snap turns rather than smooth rotation, the player stays at least 2.2 metres above the ground, and landings on the plaza are automatic and gentle (Figure 3).

![Figure 3](Report_Figures/Fig3_wand_flight_rings.png)
*Figure 3: Flying with the wand towards the golden rings, with the temple ahead.*

### 2.4 Visible reward

The objective was to ensure the environment visibly reflected player skill, not just a numerical score, as visual feedback is more engaging and meaningful than abstract points. The town below the temple was built from real OpenStreetMap street data, including a windmill and a high street, and divided into five sections, each linked to a golden ring. The town has 67 glowing parts and 13 street lamps. When the player flies through a ring, its section lights up; otherwise, it stays dark. At the finale, pressing the "Drop the Beat" button starts a countdown, lights up the entire town, triggers confetti, and shows an end card summarising the rings collected, the percentage of the town lit, and the time taken (Figure 4).

![Figure 4a](Report_Figures/Fig4a_ring_lights_town.png)
![Figure 4b](Report_Figures/Fig4b_finale_confetti.png)
*Figure 4: (a) A ring message as part of the town lights up below. (b) Confetti at the finale.*

### 2.5 Lab-topic integration

| Lab topic | Where it appears in the game |
|---|---|
| Scripting and procedural content | Editor scripts that build the flight path, characters, town and DJ stage; a beat clock that keeps the dancers in time; the splat-cleaning scripts |
| User interface | World-space start screen, subtitles that follow the view, ring messages, end card, FPS display, quality presets, volume control |
| Rendering and materials | Gaussian splats on mobile VR, a hybrid of meshes and splats, quality presets (splat size, colour detail, render scale, foveation), festival lights that switch on |
| Interaction and physics | Grabbing the wand, a physical button pressed by the hand, flight that slides along walls and roofs instead of stopping abruptly, a wand with spring "weight", vibration feedback |
| Locomotion | Walking with snap turns, guided wand flight inside a corridor, free flight after the finale, comfort vignette, no camera roll |
| Spatial audio | 3D PA speakers with a 260 m distance curve and low-pass filter, whooshes when the player passes objects, DJ voice lines, music swell at the finale |

*Table 1: How the lab topics appear in the game.*

### 2.6 Testing and performance

Performance was evaluated on the Quest 2 using an automated benchmark, with the headset resting on a desk so that it was never worn during testing. Frame rate data were taken from the headset's performance logs. Table 2 shows the effect of each change on performance, and Figure 5 shows the same data as a chart.

| Build | Change | Flight FPS | Plaza FPS |
|---|---|---|---|
| v8 | Starting point (test camera that draws the scene twice) | 6.6 | 6.4 |
| v8.1 | Removing test camera | 16.5 | 16.4 |
| v8.2 | Lighter quality preset, 150,000 splats | 29.7 | 32.0 |
| v8.6 | 75,000 splats, settings saved per version | 38.5 | 43.4 |

*Table 2: Frame rate on the Quest 2 after each fix. The target is 72 FPS.*

![Figure 5](Report_Figures/Fig6_fps_chart.png)
*Figure 5: Frame rate after each fix (from Table 2). Both views improved about six times but remained well below the 72 FPS target.*

## 3. Design Decisions and User Experience

This section outlines the decisions made, the alternatives considered, and their effect on the player experience.

**a) One-button start.** The chosen approach was a short walkthrough in which the title screen asks the player to press the A button, with later instructions built into the story. We left out a standard menu or controls screen, as it would be unnecessarily complex for new VR users. The experience begins as soon as the player presses A.

**b) The wand as controller.** The magic wand is the main controller, with the trigger setting the speed and the wand's direction setting the flight direction. The game does not use conventional thumbstick locomotion, even though it is one of the most common ways of moving in VR (Boletsis and Cedergren, 2019). Hand-based control fits the magic-wand theme and makes it feel more physical; a slight lag behind the hand makes the wand feel as if it has weight. Haptic feedback gives tactile cues during collisions and landings, so players know what happened without needing to look.

**c) Freedom is earned.** The first flight is restricted to a guided corridor, and free flight is unlocked only after the finale. Immediate free flight was avoided so that new players can get used to the wand controls in a controlled environment. The corridor also ensures that the player passes the rings. After the finale, a prompt tells the player, "Press A to fly freely over the town and the temple," so freedom feels like a reward. Invisible boundaries keep the player within the island area without visible barriers.

**d) Subtitles.** We added subtitles for the DJ's voice and all prompts, rather than relying on audio alone. This supports deaf and hard-of-hearing players and helps in noisy environments, such as labs, where audio cues may be missed. Subtitles ensure that all players receive the essential information (Figure 6).

![Figure 6](Report_Figures/Fig5_dj_subtitle.png)
*Figure 6: The DJ's first call shown as a subtitle below the view.*

## 4. Development Challenges and Problem-solving

**Flickering screen.** Early builds flickered badly, causing eye strain. We traced the issue to a leftover test camera in the scene, created by the AI assistant for taking screenshots. With two cameras active, the entire scene was rendered twice. We removed the extra camera and added a rule that only one camera may be present before each build. This fixed the flickering, and the frame rate increased from 6.6 to 16.5 FPS.

**Low frame rate.** Despite these improvements, the 72 FPS target was not reached. Profiling showed the GPU at 98% utilisation, taking 24.3 ms per frame against a 13.9 ms budget. Turning off the splat brought the plaza to 72 FPS, which identified the splat as the main bottleneck. We reduced the splat to 75,000 splats and added a lighter quality preset with reduced colour detail. This raised the frame rate to 38.5 FPS in flight and 43.4 FPS on the plaza (Table 2). These values remain below the target, as discussed in Section 6a.

**Splats have no collisions.** Gaussian splats have no solid surfaces, so the player could walk or fly through the temple. We rebuilt the interactive areas so they collide properly, aligning simple meshes to the splat and using 76 basic shapes instead of the original 105,000 collider triangles. This improved the collider fit from 9% to 74%.

**Old settings persisted.** After an update, the application still loaded the previous quality setting instead of the new default, because the setting was saved under the same name in every version. Settings are now saved per version, so each new build starts with its own settings.

**Wrong build tested.** In one instance, the profiler showed an outdated version of the application because the Unity build list still referenced an old scene. We updated the scene list so that each build now uses the correct final scene.

## 5. Use of Artificial Intelligence

Claude Code (Anthropic) was used as an AI coding assistant throughout the project. It generated most of the Unity C# scripts based on our instructions, including the flight, wand, ring and finale systems, and it also ran builds and performance tests on the Quest 2. It created most of the 3D models in Blender, including the wands, gloves, and town elements, and helped debug issues such as the screen flicker and low frame rate. The team made all design decisions, carried out headset testing, and gave final approval, with each change tested on the headset before it was committed.

Other AI tools were used for minor tasks. The DJ character was generated with Tripo and then rigged in Blender. The Gemini-generated image was used only as a mood reference for the event layout; the building remained the scanned temple. The DJ voice lines were made with the macOS text-to-speech voice "Daniel", with a PA echo added by a script. The music is "Let It Happen" by Tame Impala (2015), downloaded as an MP3 from YouTube; it is not AI-generated.

The AI assistant sometimes made mistakes, so the workflow required verification. For example, the flickering screen described in Section 4 was caused by a camera the AI left in the scene; it was identified through tester feedback and confirmed by comparing builds. The AI also set the wrong directions for the leg joints of the character rig, which we detected by measuring bone positions. On one occasion, a benchmark ran while the headset was being worn, causing eye strain; all later benchmarks were run with the headset resting on a desk.

For this report, Claude provided structural suggestions, drafted selected paragraphs from project notes, and helped with language editing. We then rewrote all the text, kept the specific facts and figures, and checked all content against the build logs. We also chose the game title, "Wake the Temple," from AI-generated suggestions.

The Gaussian splat was created using COLMAP and Brush. These are reconstruction tools that turn our phone video into 3D points, not generative AI, so the temple is based on real footage, not invented.

## 6. VR/AR Opportunities and Future Direction

**a) Open technical or design challenge.** Frame rate remains the main issue. Wake the Temple runs at between 38.5 and 43.4 FPS on the Quest 2, below the 72 FPS target, because the splats must be sorted and drawn for both eyes. This work keeps the graphics chip almost fully loaded. In addition, splats have no collisions and do not react to light, so we rebuilt the solid areas as meshes. Fast, solid, and lit splats on standalone headsets are still an unsolved problem (Kerbl et al., 2023).

**b) Business or real-world opportunity.** The pipeline makes it possible to create VR environments from phone video, without manually modelling entire buildings. This approach could be applied to heritage sites and tourism, allowing people to explore landmarks remotely, as well as to concerts at music venues and to school field trips. For heritage sites, the observed, inferred, and verified labels are essential to show visitors which elements are authentic and which have been reconstructed.

**c) Future and research direction.** Newer headsets with eye-tracked foveated rendering will likely come closer to the 72 FPS target. Level-of-detail loading for splats, with fewer splats drawn at greater distances, would also improve performance. The main research question is how to automate turning splats into meshes, with each part labelled as observed, inferred, or verified. Further testing with a larger group of real players is needed to evaluate the comfort of wand-based flight, as testing so far has been limited to a small, informal group.

## 7. Conclusion

Wake the Temple shows that mobile phone video alone can turn a real place into a virtual reality game. The temple was recreated with Gaussian splatting, with the interactive solid parts rebuilt as meshes, and a short story was built around it in which the player flies with a magic wand, lights up the town by passing through five rings, and wakes the temple at the finale. Design decisions focused on comfort and guidance, including no menus, a vignette, no camera tilt, subtitles, and haptic feedback. The main challenge was performance on the Quest 2; the flight frame rate improved from 6.6 to 38.5 FPS, although it did not reach the 72 FPS target. The key lesson was that optimisation based on measurement worked better than guesswork. With faster headsets and smarter splat loading, this pipeline could bring many more real places into VR.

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
