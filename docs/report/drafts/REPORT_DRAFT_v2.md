# Wake the Temple

## 1. Application Overview

Wake the Temple is a first-person virtual reality experience for the standalone Meta Quest 2. It has its own isolated playground: a green hillside with a small town, and at the top of the hill the Temple of Music from San Francisco, where a party is about to begin. The player hears a DJ calling everyone up to the temple, finds a magic wand and flies there to start the event.

**Gameplay loop and spatial decision making.** The game follows one simple loop: hear the call, find the wand, fly to the temple and start the party. The DJ's voice and the music coming from the temple tell the player which way to go, and the music gets louder as they get closer. During the flight, the player decides their own path by steering towards five golden rings placed to the sides of the route. Every ring they fly through lights up one part of the town below, while missed parts stay dark, so their choices can be seen straight away. After landing, the DJ announces the score, and the player presses a "Drop the Beat" button to light the whole town and start the festival.

**Technical architecture and deliberate scope.** The game is built in Unity 6 with the Universal Render Pipeline (URP) and OpenXR, and it runs on the headset without a PC. The temple was filmed on a phone and turned into a 3D Gaussian splat of 2.14 million splats, which we cleaned and then cut down to 75,000 so that the headset could draw it. The parts the player touches or walks on, such as the columns, steps and stage, were rebuilt as normal 3D meshes, while the splat is kept for the carvings and surroundings, where realism matters most. We deliberately kept the scope to one scene and one gameplay loop, and dropped earlier ideas such as a ball-throwing table, so that more time could go into performance and comfort. Frame rate was the biggest technical challenge: through profiling and optimisation it went from 6.6 FPS to 38.5 FPS in flight.

**Central design mechanic and academic context.** The main mechanic is the magic wand. The player grabs it, points it to steer and holds the trigger to keep flying. This one object brings together interaction, movement and reward, because steering well through the rings is what lights up the town. To deal with motion sickness, a dark vignette narrows the view at high speed and the landing is automatic, following Fernandes and Feiner (2016), who showed that narrowing the field of view during movement reduces discomfort. The temple itself uses 3D Gaussian Splatting (Kerbl et al., 2023), a recent method for showing real places in real time. Running it on a mobile headset is still an open problem, and this project tests how far it can be pushed while applying the topics from the lab sessions (Section 2.5).

---

## 2. Design and Implementation

Each part below follows the same order: what we wanted to achieve, why it mattered, how we built it, and how we know it worked.

### 2.1 Real place

The main goal was to make the temple look like the real building, using nothing more than a phone video. Modelling the temple by hand would have taken weeks and would still have looked less real than a scan. We split the video into frames with ffmpeg and used COLMAP to work out the camera position for every frame (Schönberger and Frahm, 2016); all 583 frames were placed. Brush then trained the splat for 30,000 steps, which gave 2.14 million splats. We cleaned it with our own Python scripts and SuperSplat: cropping the scene, straightening a lean of about 7 degrees, scaling it to metres and removing 5,591 smeared splats on the stage. For the Quest, we kept the 75,000 most important splats, judged by how solid and how large each one is, and these still hold 80.5% of the original importance (Figure 1).

A splat has no solid surface, so the player would fall or fly straight through it. The columns, stage and steps were therefore measured from the splat and rebuilt as clean meshes, with colliders fitted on top. Each rebuilt part is labelled as observed, inferred or verified, so it is clear what came straight from the scan and what we had to work out. The overlap between the colliders and the scanned stone rose from 9% to 74%.

### 2.2 Guidance without menus

The goal was that the player always knows where to go without opening a map or a menu. Floating menus pull the player out of the world, which is the opposite of what a VR experience should do. From the starting point, the temple can be seen on top of the hill. The DJ's voice comes over the PA speakers, and the music is placed in 3D space with a custom distance curve, so it can be heard from up to 260 m away and gets louder as the player gets closer. A low-pass filter also makes it sound muffled from far away and clearer up close. A trail of fireflies then leads into the forest to the wand. In short, following the sound is what the player does (Figure 2).

![Figure 1](Report_Figures/Fig1_splat_150k_vs_75k.png)
*Figure 1: The temple splat at 150,000 and 75,000 splats. The cut keeps almost all of the visible detail.*

![Figure 2](Report_Figures/Fig2_temple_visible_from_town.png)
*Figure 2: The temple stays visible on top of the hill, so the player always has a goal in sight.*

### 2.3 Comfortable flight

The goal was flight that feels free but does not make people sick. Cybersickness happens when the eyes see movement while the inner ear feels the body standing still (LaViola, 2000), and it was the biggest risk for a flying game. Instead of one big fix, we used several small ones together. The head camera never tilts or rolls on its own; banking is shown through the wand, the hands, the sound and vibration instead. A dark vignette closes in as speed goes up, following Fernandes and Feiner (2016). Turning at take-off uses snap turns rather than smooth rotation, the player always stays at least 2.2 m above the ground, and the landing on the plaza is automatic and soft (Figure 3).

![Figure 3](Report_Figures/Fig3_wand_flight_rings.png)
*Figure 3: Flying with the wand towards the golden rings, with the temple ahead.*

### 2.4 Visible reward

The goal was that the player's skill changes the world, not just a number on a screen. A score on its own is easy to ignore, but a change you can see in the world feels more personal. The town below the temple was laid out from real OpenStreetMap street data, with 34 houses, a church, a windmill and a high street. It is split into five sections, each linked to one golden ring, with 67 glowing parts and 13 street lamps in total. A section lights up when its ring is flown through and stays dark if the ring is missed. At the finale, pressing "Drop the Beat" starts a count-in, lights the whole town, fires confetti and shows an end card with the rings collected, the percentage of the town lit and the time taken (Figure 4).

![Figure 4a](Report_Figures/Fig4a_ring_lights_town.png)
![Figure 4b](Report_Figures/Fig4b_finale_confetti.png)
*Figure 4: (a) A ring message as part of the town lights up below. (b) Confetti at the finale.*

### 2.5 Lab-topic integration

| Lab topic | Where it appears in the game |
|---|---|
| Scripting and procedural content | Editor scripts that build the flight path, characters, town and DJ stage; a beat clock that keeps the dancers in time; the splat-cleaning scripts |
| User interface | World-space start screen, subtitles that follow the view, ring messages, end card, FPS display, quality presets, volume control |
| Rendering and materials | Gaussian splats on mobile VR, a hybrid of meshes and splats, quality presets (splat size, colour detail, render scale, foveation), festival lights that switch on |
| Interaction and physics | Grabbing the wand, a physical button pressed by the hand, flight that slides along walls and roofs instead of stopping dead, a wand with spring "weight", vibration feedback |
| Locomotion | Walking with snap turns, guided wand flight inside a corridor, free flight after the finale, comfort vignette, no camera roll |
| Spatial audio | 3D PA speakers with a 260 m distance curve and low-pass filter, whooshes as the player passes objects, DJ voice lines, the music swelling at the finale |

*Table 1: How the lab topics appear in the game.*

### 2.6 Testing and evidence

Performance was measured on the Quest 2 with an automated benchmark while the headset sat on a desk, so nobody had to wear it during long test runs. The frame rate was read from the headset's own performance log. Table 2 shows how each fix changed it.

| Build | Change | Flight FPS | Plaza FPS |
|---|---|---|---|
| v8 | Starting point (stray test camera drawing the scene twice) | 6.6 | 6.4 |
| v8.1 | Test camera removed | 16.5 | 16.4 |
| v8.2 | Lighter quality preset, 150,000 splats | 29.7 | 32.0 |
| v8.6 | 75,000 splats, settings saved per version | 38.5 | 43.4 |

*Table 2: Frame rate on the Quest 2 after each fix. The target is 72 FPS.*

![Figure 6](Report_Figures/Fig6_fps_chart.png)
*Figure 6: Frame rate after each fix (data from Table 2). Both views improved about six times, but stayed below the 72 FPS target.*

---

## 3. Design Decisions and User Experience

Each decision below names the option we chose, the one we turned down, and what it means for the player.

**a. One-button start.** Our decision was to have a small walkthrough where the title says to press A and the story teaches the rest. We rejected a typical menu or a controls screen, because a menu has more risk of making things complicated for new VR users. The game starts quickly, and pressing A is the only thing the player needs to know.

**b. The wand is the controller.** Our decision was to make the magic wand the main controller, where the trigger sets the speed and pointing the wand steers the flight. We rejected the usual thumbstick flying, even though continuous thumbstick movement is one of the most common ways to move in VR (Boletsis and Cedergren, 2019). Steering with the hand fits the idea of a magic wand and feels more physical, so the wand also lags slightly behind the hand, as if it has real weight. The player feels small vibrations when they bump into something or land, so they know what happened without looking.

**c. Freedom is earned.** Our decision was to keep the first flight inside a guided corridor, and only unlock free flight after the finale. We rejected giving free flight from the start. New players need to learn the wand controls safely first, and a guided path also keeps them on the way to the rings. After the finale, the game says "Press A to fly freely over the town and the temple", so free flight feels like a reward, and invisible limits keep the player over the island without any walls in sight.

**d. Hear it and read it.** Our decision was to show subtitles for the DJ voice and for every prompt. We rejected audio only. Some players are deaf or hard of hearing, and a room like the lab can be too noisy to hear the voice clearly. With subtitles, no player misses a cue (Figure 5).

![Figure 5](Report_Figures/Fig5_dj_subtitle.png)
*Figure 5: The DJ's first call shown as a subtitle under the view.*

---

## 4. Development Challenges and Problem-solving

**Flickering screen.** Early builds flickered badly in the headset and caused eye strain. The cause was a leftover test camera in the scene, created by the AI assistant for screenshots, so two cameras were drawing the whole scene at the same time. We deleted it and added a rule to check for exactly one camera before every build. The flicker stopped, and the frame rate went from 6.6 to 16.5 FPS straight away.

**Low frame rate.** Even after that, the game was far below the 72 FPS target. Measuring showed that the graphics chip was 98% busy and needed about 24 ms per frame, against a budget of 13.9 ms. With the splat switched off, the plaza reached 72 FPS, which proved the splat was the main cost. We cut it down to 75,000 splats and added a lighter quality preset with simpler colour detail. Flight went up to 38.5 FPS and the plaza to 43.4 FPS (Table 2). This is still below the target, which we come back to in Section 6a.

**Splats have no collisions.** A Gaussian splat is only points of colour, so the player could walk or fly straight through the temple. We rebuilt the parts the player touches as simple meshes that line up with the splat, using 76 simple shapes in place of about 105,000 collider triangles. The collider fit went from 9% to 74%.

**Old settings coming back.** After an update, the game kept loading an old saved quality setting instead of the new one. The setting was saved under the same name for every version. We saved it per version instead, so each new build starts with its own defaults.

**Wrong build being tested.** The profiler once showed an early version of the game. Unity's build list still pointed at an old scene. We fixed the scene list, so every build now uses the final scene.

---

## 5. Use of Artificial Intelligence

We used Claude Code (Anthropic) as an AI coding assistant throughout this project. It wrote most of the Unity C# scripts from our instructions, including the flight, wand, ring and finale systems, and it ran the builds and the performance tests on the Quest 2. It also helped build 3D models in Blender, such as the wand, gloves and town pieces, and it helped find the causes of problems such as the flickering screen and the low frame rate. All design decisions, headset testing and final choices were ours, and every change was checked in the headset before we kept it.

Other AI tools were used for smaller parts. The DJ character was generated with Tripo and then rigged in Blender. A Gemini image was used only as a mood reference for the event layout; the building itself stayed the scanned temple. The DJ voice lines were made with the macOS text-to-speech voice. [State how the music loop was made.]

The AI was not always right, and checking its work was part of the process. The flickering screen in Section 4 came from a camera the AI had left in the scene, which we found from a tester's description and confirmed by comparing builds. It assumed the wrong direction for the leg joints on our character rig, which we caught by measuring the bone positions. It also once ran a benchmark while the headset was being worn, which caused eye strain; after that, benchmarks were only run with the headset on the desk.

For this report, Claude suggested the structure, drafted some of the paragraphs from our notes and helped edit the language. We rewrote the text, chose what to keep, and checked every fact and number against our own build logs. The game name "Wake the Temple" was also chosen from AI suggestions.

The Gaussian splat itself was made with COLMAP and Brush. These are reconstruction tools that turn our phone video into 3D points, not generative AI, so the temple is based on real footage and not invented.

---

## 6. VR/AR Opportunities and Future Direction

**a. Open technical or design challenge.** Frame rate is still the main problem. The game runs at 38.5 to 43.4 FPS on the Quest 2, below the 72 FPS target, because sorting and drawing the splat for both eyes keeps the graphics chip almost fully busy. Splats also have no collisions and do not react to light, so the solid parts had to be rebuilt as meshes. Making splats fast, solid and lit on a standalone headset is still unsolved (Kerbl et al., 2023).

**b. Business or real-world opportunity.** Our pipeline turns a phone video into a VR place without modelling the whole building by hand. This could serve heritage sites and tourism, where people could explore a landmark from anywhere, as well as virtual concerts for music venues and virtual field trips for schools. For heritage in particular, the observed, inferred and verified labels matter, because visitors should know which parts are real and which were reconstructed.

**c. Future and research direction.** Newer headsets with eye-tracked foveated rendering could get close to 72 FPS, and loading the splat in levels of detail, with fewer splats far away, would help too. The key research question is how to turn splats into clean meshes automatically, with each part marked as observed, inferred or verified. Finally, a study with real players would test whether wand flight is truly comfortable, because so far our testing has been small and informal.

---

## 7. Conclusion

Wake the Temple shows that a real place can be turned into a VR experience from just a phone video. We built the temple as a Gaussian splat, rebuilt the parts the player touches as meshes, and made a short story where the player flies with a magic wand, lights up the town through five rings and wakes the temple in a finale. Our design choices focused on keeping the player comfortable and guided without menus, with a vignette, no camera tilt, subtitles and haptic feedback. The biggest challenge was performance on the Quest 2: we raised flight from 6.6 to 38.5 FPS but did not reach the 72 FPS target. The main lesson was that measuring first, then fixing, worked far better than guessing. With faster headsets and smarter splat loading, this pipeline could bring many more real places into VR.

---

## 8. Works Cited

**Academic sources**

Boletsis, C. and Cedergren, J.E. (2019) 'VR locomotion in the new era of virtual reality: an empirical comparison of prevalent techniques', *Advances in Human-Computer Interaction*, 2019, article 7420781. doi:10.1155/2019/7420781.

Fernandes, A.S. and Feiner, S.K. (2016) 'Combating VR sickness through subtle dynamic field-of-view modification', *2016 IEEE Symposium on 3D User Interfaces (3DUI)*, pp. 201–210. doi:10.1109/3DUI.2016.7460053.

Kerbl, B., Kopanas, G., Leimkühler, T. and Drettakis, G. (2023) '3D Gaussian Splatting for real-time radiance field rendering', *ACM Transactions on Graphics*, 42(4), article 139. doi:10.1145/3592433.

LaViola, J.J. (2000) 'A discussion of cybersickness in virtual environments', *ACM SIGCHI Bulletin*, 32(1), pp. 47–56. doi:10.1145/333329.333344.

Schönberger, J.L. and Frahm, J.-M. (2016) 'Structure-from-Motion revisited', *Proceedings of the IEEE Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 4104–4113.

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
