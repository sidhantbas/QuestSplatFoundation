# ActionMan (Tripo test character)

- Source: Tripo Studio (Smart Low Poly + Auto Rig), received through the DCC Bridge as `action_man_3d_model.fbx`
  (moved here from `Assets/TripoModels/`, which the bridge auto-deletes after 7 days).
- 22,074 triangles, one SkinnedMeshRenderer, 65-bone Mixamo skeleton (`mixamorig:*`, fingers included).
  Import: Rig = Humanoid, avatar created from this model (valid). No animation clips yet.
- Native height 1.11 m; `ActionMan.prefab` is scaled to 1.8 m.
- `action_man_fixed_weights.asset`: the mesh with corrected skin weights. Tripo's auto-rig tied ~1,600 holster/hip
  vertices to the forearm and hand bones (the A-pose hand hangs against the holster), so raising an arm tore the
  holster upwards. Any vertex weighted to an arm bone but outside a capsule around that arm (upper arm 8/6.5 cm,
  forearm 5 cm, palm 3 cm, fingers 1.8 cm, at native scale) now follows the thigh (below the hips) or the hips.
  Hands checked unchanged. `ActionMan.prefab` uses this mesh; the FBX is untouched.
- `Tools/*.eval.txt`: the fix and the pose test, run with `unity command script eval "$(cat ...)"`.
