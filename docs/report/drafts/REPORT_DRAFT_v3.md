# Wake the Temple

## 1. Application Overview

Wake the Temple is a first-person virtual reality experience for the standalone Meta Quest 2. It has its own isolated playground: a green hillside with a small town, and at the top of the hill the Temple of Music from San Francisco, where a party is about to begin. The player hears a DJ calling everyone up to the temple, finds a magic wand and flies there to start the event.

**Gameplay loop and spatial decision making.** The game has one loop: hear the call, find the wand, fly to the temple and start the party. The DJ's voice and the music coming from the temple guide the player in the right direction and become louder as they move towards. While flying, the player navigates by themselves, choosing the route based on the five golden rings to the sides of the path. Every ring they fly through lights up one part of the town, while those not visited remain dark, so the player sees the results of their decision making immediately. Upon arrival to the temple, the DJ announces their score, and the player hits a "Drop the Beat" button, lighting up the whole town and starting the festival.

**Technical architecture and deliberate scope.** The game is developed in Unity 6 with the Universal Render Pipeline (URP) and OpenXR, and runs on the headset without a PC connection. The temple was captured in a video on a phone and converted to the 3D Gaussian splat with 2.14 million splats. We cleaned and then reduced it to 75,000 splats to make sure that the headset is capable of rendering the scene. Those parts that need to collide and respond to touch, like columns, steps and the stage, are rebuilt from the splat as regular 3D meshes, leaving the splat for the carved and surrounding parts, where the realism of the scene plays the main role. We deliberately kept the scope to one scene and one gameplay loop, dropping other ideas such as a table for throwing a ball, to give more time to performance and comfort. Frame rate was the largest challenge: thanks to the profiling and optimisations it raised from 6.6 FPS to 38.5 FPS in flight.

**Central design mechanic and academic context.** The central mechanic of the game is the magic wand. The player picks it up, holds and points to the direction of the flight. One single object becomes the source of interaction, movement and rewards, as it is good steering that lights up the town. To mitigate the motion sickness, a dark vignette narrows the field of view during fast flights and the landing is automatic, based on the works by Fernandes and Feiner (2016), who demonstrated that narrowing the field of view during movement reduces discomfort. The temple is made with the technique of 3D Gaussian Splatting (Kerbl et al., 2023), which is a recently developed technology for rendering real places in real time. Rendering it on a mobile headset is an open research question, and this game is a test of how far it can be pushed with application of the lab topics (Section 2.5).

## 2. Design and Implementation

Every section below follows the same structure: what we wanted to achieve, why it was important, how we achieved it and how we knew it was achieved.

### 2.1 Real place

The main goal was to make the temple look like the actual building with only a help of a phone video. Manually modelling the temple would take weeks and still would look less realistic than a scan. We cut the video into frames with ffmpeg, then used COLMAP to figure out the position of the camera for each frame (Schönberger and Frahm, 2016); all 583 frames were reconstructed. Brush then trained the splat for 30,000 steps, resulting in 2.14 million splats. We cleaned the splat with our own Python scripts and SuperSplat: trimming of the scene, fixing the leaning of about 7 degrees, scaling it to meters and removing 5,591 smeared splats on the stage. For the Quest, we trimmed the splat and retained 75,000 most important splats by their solidity and size. Thus, we retain 80.5% of the importance of the original splat (Figure 1).

A splat has no solid surface, so the player would be able to fall or fly through it. Thus, columns, stage and steps were measured from the splat and rebuilt as normal 3D meshes, with colliders applied to them. Every rebuilt part is tagged as observed, inferred or verified, so it is known whether it directly came from the scan or was calculated by us. The overlap between the colliders and the scanned stone increased from 9% to 74%.

### 2.2 Guidance without menus

The goal was to give the player always knowing where to go without having to open a map or a menu. The floating menus pull the player outside the world, and this effect is the opposite of what a VR experience should do. From the starting point, the temple is visible on top of the hill. DJ's voice reaches the player through the PA speakers, and the music is positioned in 3D space with a custom distance curve, reaching up to 260 m distance and becoming louder the closer the player moves. Also, a low-pass filter makes it more muffled the farther and louder the closer. A trail of fireflies then guides the player into the forest to the wand. Summing up, following the sound is what the player does (Figure 2).

![Figure 1](Report_Figures/Fig1_splat_150k_vs_75k.png)
*Figure 1: The temple splat with 150,000 and 75,000 splats. The trimmed splat retains almost all of the visible detail.*

![Figure 2](Report_Figures/Fig2_temple_visible_from_town.png)
*Figure 2: The temple is visible on top of the hill, providing the goal.*

### 2.3 Comfortable flight

The goal was the flight that feels free, but does not make people sick. Cybersickness occurs when the eyes see the movement, but the inner ear senses the body standing still (LaViola, 2000), which was the main risk for a flying game. Instead of one big fix, we used several small ones. The head camera never rotates on tilt or roll axis independently; banking is indicated with the wand, the hands, the sound and the vibration feedback. A dark vignette narrows the field of view as the speed increases, based on the works of Fernandes and Feiner (2016). Turning during take-off uses snap turns instead of smooth rotation, the player always stays at least 2.2 m above the ground, and the landing on the plaza is automatic and gentle (Figure 3).

![Figure 3](Report_Figures/Fig3_wand_flight_rings.png)
*Figure 3: Flying with the wand towards the golden rings, with the temple ahead.*

### 2.4 Visible reward

The goal was that the player's skills affect the world, not just a number on a screen. A simple score is easily ignored, but something that you can see in the world is more personal. The town under the temple was built from the real OpenStreetMap street data, containing 34 houses, a church, a windmill and a high street. It is divided into five sections, each connected to one of the golden rings, with 67 parts of the town and 13 street lamps in total. A section lights up when its ring is successfully flown through and remains dark otherwise. At the finale, hitting the "Drop the Beat" button starts the count-in, lights up the whole town, throws confetti and shows the end card with rings collected, the percent of the town lit and the time spent (Figure 4).

![Figure 4a](Report_Figures/Fig4a_ring_lights_town.png)
![Figure 4b](Report_Figures/Fig4b_finale_confetti.png)
*Figure 4: (a) A ring message as a part of the town lights up below. (b) Confetti at the finale.*

### 2.5 Lab-topic integration

| Lab topic | Where it appears in the game |
|---|---|
| Scripting and procedural content | Editor scripts that build the flight path, characters, town and DJ stage; a beat clock that keeps the dancers in time; the splat-cleaning scripts |
| User interface | World-space start screen, subtitles that follow the view, ring messages, end card, FPS display, quality presets, volume control |
| Rendering and materials | Gaussian splats on mobile VR, a hybrid of meshes and splats, quality presets (splat size, colour detail, render scale, foveation), festival lights that switch on |
| Interaction and physics | Grabbing the wand, a physical button pressed by the hand, flight that slides along walls and roofs instead of stopping abruptly, a wand with spring "weight", vibration feedback |
| Locomotion | Walking with snap turns, guided wand flight inside a corridor, free flight after the finale, comfort vignette, no camera roll |
| Spatial audio | 3D PA speakers with a 260 m distance curve and low-pass filter, whooshes when the player passes by the objects, DJ voice lines, music swell at the finale |

*Table 1: How the lab topics appear in the game.*

### 2.6 Testing and evidence

Performance was measured on the Quest 2 using an automated benchmark while the headset was resting on a desk, so it did not require wearing it during lengthy testing. The frame rate was obtained from the performance logs of the headset. Table 2 shows how each fix affects the performance.

| Build | Change | Flight FPS | Plaza FPS |
|---|---|---|---|
| v8 | Starting point (test camera that draws the scene twice) | 6.6 | 6.4 |
| v8.1 | Removing test camera | 16.5 | 16.4 |
| v8.2 | Lighter quality preset, 150,000 splats | 29.7 | 32.0 |
| v8.6 | 75,000 splats, settings saved per version | 38.5 | 43.4 |

*Table 2: Frame rate on the Quest 2 after each fix. The target is 72 FPS.*

![Figure 6](Report_Figures/Fig6_fps_chart.png)
*Figure 6: Frame rate after each fix (from Table 2). Views improved about six times, but remained below the 72 FPS target.*

## 3. Design Decisions and User Experience

This section lists the decision we made, alternative options considered and how they affect the player.

**a. One-button start.** Our decision was to have a brief walkthrough where the title tells the player to press the A button, and the story teaches the rest. We decided against a standard menu or a controls screen, as menu carries more risks of complicating the experience for new VR users. The game starts quickly, and the only thing the player needs to do is to press the A button.

**b. The wand is the controller.** Our decision was to have the magic wand as the main controller, with the trigger setting the speed and pointing of the wand setting the direction of the flight. We decided against the usual thumbstick flight, despite the continuous thumbstick movement being one of the most popular methods of moving in VR (Boletsis and Cedergren, 2019). Hand control fits the idea of the magic wand and makes it feel more physical, so the wand also has slight lag relative to the hand, as if it had real weight. Player feels small vibrations when they bump into something or land, so they know what happened without looking.

**c. Freedom is earned.** Our decision was to keep the first flight inside a guided corridor, and unlock the freedom of flight only after the finale. We decided against starting with the freedom of flight. New players need to learn the wand controls safely first, and the guided corridor also keeps them on the path to the rings. After the finale, the game suggests "Press A to fly freely over the town and the temple", so the freedom of flight feels rewarding, and the invisible limits ensure that the player stays over the island without any visible walls around.

**d. Hear it and read it.** Our decision was to add subtitles for the DJ voice and for every prompt. We decided against audio only. Some players are deaf or hard of hearing, and a room like the lab can be too noisy for the voice to be clearly heard. With subtitles, no player misses the cues (Figure 5).

![Figure 5](Report_Figures/Fig5_dj_subtitle.png)
*Figure 5: First DJ's voice call shown as a subtitle under the view.*

## 4. Development Challenges and Problem-solving

**Flickering screen.** Early builds of the game had a significant flickering in the headset and caused the eye strain. The reason for it was a leftover test camera in the scene, which was created by the AI assistant for taking screenshots. There were two cameras drawing the entire scene at the same time. We deleted the extra camera and added a rule to check for the exact number of one camera before every build. The flickering disappeared, and the frame rate increased from 6.6 to 16.5 FPS.

**Low frame rate.** Despite that, the game was far from achieving the 72 FPS target. Measuring showed that the graphics chip was 98% occupied and required about 24 ms per frame, compared to 13.9 ms budget. With the splat disabled, the plaza reached 72 FPS, proving that the splat was the main factor. We reduced it to 75,000 splats and added a lighter quality preset with less colour details. Now the flight FPS is 38.5 and the plaza FPS is 43.4 (Table 2). This is still below the target, which we return to in Section 6a.

**Splats have no collisions.** A Gaussian splat has no solid surfaces, and the player could walk or fly through the temple. We rebuilt those parts that the player interacts with as simple meshes aligned to the splat, using 76 simple shapes instead of about 105,000 collider triangles. The collider fit improved from 9% to 74%.

**Old settings coming back.** After the update, the game kept loading an old saved quality setting instead of the new one. The setting was saved under the same name for every version. We started saving settings per version, so every new build starts with its own defaults.

**Wrong build being tested.** The profiler showed an old version of the game once. The list of builds in Unity still pointed to an old scene. We fixed the list of scenes, so every build now uses the final scene.

## 5. Use of Artificial Intelligence

We used Claude Code (Anthropic) as an AI coding assistant during this entire project. It generated most of the Unity C# scripts from our instructions, including the flight, wand, ring and finale systems, and performed the builds and performance tests on the Quest 2. It also helped to create 3D models in Blender, such as the wand, gloves and pieces of the town, and assisted in finding the reasons for problems such as the flickering screen and the low frame rate. All design decisions, headset testing and the final decisions were made by us, and every change was tested in the headset before it was committed.

Other AI tools were used for the minor tasks. The DJ character was generated with Tripo and then rigged in Blender. The image created with Gemini was only used as the mood reference for the event layout; the building remained the scanned temple. The DJ voice lines were made with the macOS text-to-speech voice "Daniel", with a PA echo added by a script. The music is "Let It Happen" by Tame Impala (2015), downloaded as an MP3 from YouTube; it is not AI-generated.

The AI was not always right, and checking its work was the part of the process. Flickering screen in Section 4 was caused by the camera left in the scene by the AI, discovered through the tester's description and confirmed through comparison of builds. It guessed the wrong directions for the leg joints of our character rig, discovered through measuring the bones' positions. It once ran a benchmark with the headset being worn, causing the eye strain; from then on, benchmarks were only run with the headset resting on a desk.

For this report, Claude suggested the structure, drafted some paragraphs from our notes and assisted with editing the language. All the text was rewritten, some facts and numbers were chosen to keep, and everything was double-checked against our build logs. Game name "Wake the Temple" also was chosen using AI suggestions.

Gaussian splat itself was created using COLMAP and Brush. They are reconstruction tools which turn our phone video into 3D points, and not generative AI, so the temple is based on real footage and not invented.

## 6. VR/AR Opportunities and Future Direction

**a. Open technical or design challenge.** Still, frame rate is the issue. Wake the Temple runs between 38.5 and 43.4 FPS on Quest 2, below 72 FPS target due to sorting and drawing of splat for both eyes. Rendering graphics chip is loaded by sorting and drawing of splats almost entirely. Additionally, splats have no collisions and do not react to light, so the solid areas have been rebuilt as meshes. Fast, solid, and lit splats on standalone headset is still an unsolved problem (Kerbl et al., 2023).

**b. Business or real-world opportunity.** Our pipeline creates VR world out of a phone video without the need to model entire building manually. It could be used for heritage sites and tourism, so the tourists could explore the landmarks from any place, as well as concerts for music venues and field trips for schools. In case of heritage sites, observed, inferred and verified labels are important since tourists should be aware which part is real and which was reconstructed.

**c. Future and research direction.** More advanced headsets with eye-tracked foveated rendering will probably manage to get close to 72 FPS. In addition, loading the splat in level of details, meaning less splats in distance will make a difference. The key research question here is how to transform splats into meshes automatically, labelling each part as observed, inferred, or verified. Finally, research with real players will check whether flying with wand is really comfortable since currently we tested it with a small group informally.

## 7. Conclusion

Wake the Temple proved that real world could be converted into VR game using just a phone video. We recreated the temple using Gaussian splat, rebuilt the solid parts which could be interacted with the player as meshes, and created a short story where the player fly with a magic wand, illuminate the town passing five rings and wake the temple at the finale. Design decisions in this game aimed at creating comfortable and guided experience without menus, vignette, no camera tilt, subtitles, and haptic feedback. The major challenge was performance on the Quest 2: we increased flight frame rate from 6.6 to 38.5 but still did not reach 72 FPS target. The main lesson was that measuring first and fixing later approach worked much better than guessing. With faster headsets and intelligent splat loading our pipeline can bring VR many more places.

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
