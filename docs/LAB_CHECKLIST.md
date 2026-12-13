# Quest 2 lab day: checklist

Three APKs. They install **side by side** (different app IDs), so you can compare them:

| APK | Scene | App ID | In the headset |
|---|---|---|---|
| `Builds/Android/Temple_lab_v1.apk` | `Temple.unity` (v3 splat + Blender structure) | `com.DefaultCompany.QuestSplatFoundation` | "QuestSplatFoundation" |
| `Builds/Android/TempleV4_hybrid_v1.apk` | `TempleV4_Hybrid.unity` (v4 cleaned splat + ProBuilder meshes, lighter landscape) | `com.DefaultCompany.QuestSplatFoundation.v4hybrid` | "Temple V4 Hybrid" |
| `Builds/Android/TempleV4_DJSet_v1.apk` | `TempleV4_DJSet.unity` (v4 hybrid + DJ set, NPCs, **wand journey** + music) | `com.DefaultCompany.QuestSplatFoundation.djset` | "Temple DJ Set" |

**Try the DJ Set first** (newest: the wand journey). v4 hybrid is the same temple without the party; v1 is the fallback.

## Bring
- This Mac, charged; a **USB-C data cable** (charge-only cables won't work)
- The APK also copied to a USB stick / cloud drive, in case the lab installs from its own PC

## Before you put the headset on (5 min)
1. **Developer Mode must be on** for that headset. Without it the APK can't be installed.
   - Ask the lab staff. It's set in the Meta Horizon phone app (Devices → Headset settings → Developer Mode),
     by the account that owns the headset.
2. Plug the Quest into the Mac. In the headset, accept **"Allow USB debugging"** (tick "Always allow").
3. Check the connection:
   ```
   ADB=/Applications/Unity/Hub/Editor/6000.3.28f1/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb
   $ADB devices          # must list one device as "device" (not "unauthorized")
   ```
4. Install and start:
   ```
   $ADB install -r ~/UnityProjects/QuestSplatFoundation/Builds/Android/TempleV4_DJSet_v1.apk
   $ADB install -r ~/UnityProjects/QuestSplatFoundation/Builds/Android/TempleV4_hybrid_v1.apk
   $ADB install -r ~/UnityProjects/QuestSplatFoundation/Builds/Android/Temple_lab_v1.apk
   $ADB shell monkey -p com.DefaultCompany.QuestSplatFoundation.djset 1        # start DJ Set (wand journey)
   $ADB shell monkey -p com.DefaultCompany.QuestSplatFoundation.v4hybrid 1     # start v4 hybrid
   $ADB shell monkey -p com.DefaultCompany.QuestSplatFoundation 1              # start v1
   ```
   In the headset it's also under **Library → Unknown Sources**.

## In the headset
- Left stick = walk, right stick = turn
- **B (right)** = quality: HIGH → MEDIUM → LOW (starts at MEDIUM)
  - v4 hybrid: MEDIUM hides the truck splat and draws rocks only to 90 m (LOW 60 m, HIGH 150 m + truck)
- **Y (left)** = hide / show the FPS readout
- FPS readout colours: green ≥ 70, yellow 55–70, red < 55. The Quest 2 aims for 72.

### DJ Set: the wand journey
1. You start on the **meadow**, far below the temple. Music is faint. The DJ calls you (~8 s).
2. A glowing **wand** appears in front of you. Reach out and squeeze **grip or trigger** near it
   (after 10 s any grip/trigger press works).
3. It swings under you. **Hold the trigger to fly** (half-pressed = slower). Let go = glide to a hover.
4. It flies a set path over the hill (~25 s at full speed). You always face the temple; look around freely.
   The edges of your view darken at speed (comfort vignette).
5. It slows down by itself and lands you on the plaza. Walking comes back. Music is loud here.
- Check: music gets **louder and brighter** as you get closer; DJ + dancers move **on the beat**.
- Check: any **motion sickness** in the flight? (if yes: slower cruise or stronger vignette, tune on the Mac)

## What to measure (write it down)
| Spot | APK | Preset | FPS | Worst ms | Looks OK? |
|---|---|---|---|---|---|
| During the flight | DJ | MEDIUM | | | |
| Plaza, dancers in view | DJ | MEDIUM | | | |
| Plaza, facing the temple | v4 | MEDIUM | | | |
| Under the arch / stage | v4 | MEDIUM | | | |
| Inside the colonnade | v4 | MEDIUM | | | |
| Worst spot | v4 | LOW | | | |
| Best spot | v4 | HIGH | | | |
| Plaza, facing the temple | v1 | MEDIUM | | | |

## If something goes wrong
- `adb devices` is empty → another cable, or Developer Mode is off
- "unauthorized" → put the headset on and accept the USB prompt
- Black screen / no temple → collect a log: `$ADB logcat -d -s Unity > ~/Desktop/quest_log.txt`
- Very low FPS even on LOW → note where you were standing; the splat needs cutting down (fix later on the Mac)
- v4 hybrid: walk up the **stage steps** and onto a **colonnade deck**: it should glide (ramp colliders), not snag
