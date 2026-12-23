# VR Classroom Goals

## Network

### Networking Plans

- Use Mirror
- Use adapter to adapt PlacableFactoryItem
  - call placable items methods if access permited. 
- Create new NetItemPlacer for placing networked items
  - The methods cannot be overridden if inheriting from the Placer.
  - Inherit from placer and ask Mannager for permission.
- Create Prefabs that have a network transform and network identity
- Create a NetItemFactory new factory to spawn networked factoriey items.
-

##

## Roadmap (order of work)

1. Room setup mode - built (PR 1). Workshop menu, placement, desk and chair snapping, RoomSetup scene.
2. Unity 6.7 upgrade (6000.7.1f1) - in progress (PR 2). Paused while the asset side project is done.
3. Asset generation, round 1 - done in this branch. 12 new furniture pieces and 3 new bigger blank rooms (details below).
4. Graphics step - likely move to URP. Furniture materials are plain Standard-shader materials, so the render pipeline converter can upgrade them.
5. Asset upload option - teachers or developers add their own digital assets (details below).
6. Asset creator app - a separate app that makes digital assets (details below).

Steps 5 and 6 may move; their place in the order is a suggestion.

## Asset generation

Goal: a growing library of classroom furniture and room shells that work in room setup without hand-building each one in Unity.

### Round 1 (done)
- Generator: `Tools/AssetGen/generate_furniture.py`. Describes each piece as a list of boxes and writes the Unity prefab, materials, menu icon, factory and menu item. Re-running it rewrites the same files with the same GUIDs, so edits belong in the script, not in the generated files.
- 12 new pieces in room setup (all in `Assets/RoomSetup/Prefabs/Furniture`):
  - Chairs: Stool, Armchair, Bench, Tablet Arm Chair, Folding Chair
  - Tables: Teacher Desk, Long Table, Lectern, Computer Desk, Low Reading Table
  - Storage (new menu category): Bookshelf, Storage Cabinet
- 3 new blank rooms, all bigger than the 9 x 7 m classroom (`Assets/Scripts/RoomSetup/RoomTemplates.cs`):
  - Large Classroom 12 x 9 m, 3.4 m high
  - Lecture Hall 18 x 12 m, 4.2 m high
  - L-Shaped Learning Space (16 x 12 m footprint with a side wing), 3.6 m high
- Choosing a room: in room setup, while the room is still empty, press K (VR: click the left stick) to go to the next blank room. Once furniture is placed, the room is locked in. The room height is saved with the room.

### Known limits of round 1
- Pieces are built from simple boxes, so they look blocky next to the Polyworld models. Fine for layout; swap in better models later by pointing the factory at a new prefab with the same id.
- The Armchair, Bench and Tablet Arm Chair snap like other chairs, but the Tablet Arm Chair's desk surface is not part of the table snapping.
- Not yet checked in the Unity editor (the cloud session cannot run Unity). Please open RoomSetup and look through the new menu items.

### Next rounds
- More pieces by the same method (round tables, lab benches, carpets, wall shelves, a teacher cart).
- More rooms: a computer lab and a gym-size hall.
- Move the room choice into the start menu.

## Asset upload option (planned)

Let a user bring their own digital assets into the room setup menu.
- Formats: glTF/GLB first (small, includes materials), then FBX/OBJ. Textures as PNG/JPG.
- Where: an "Imported" category in the room setup menu, loaded at runtime from a folder on the device (`Application.persistentDataPath/Assets/`), so no Unity rebuild is needed.
- On import: measure bounds, add colliders (box or convex), place the pivot on the floor, make a menu icon automatically, give it an id and write a small JSON description (name, category, size, type: floor or wall item).
- Safety: size and polygon limits for Quest, files only from the local folder in the first version, no network downloads.
- Open question: who uploads (teacher in VR, or an admin on a PC)? PC-side first is simpler because the Quest has no file picker.

## Separate asset creation app (planned)

A standalone app (not inside the VR classroom) for making digital assets for the classroom.
- Users: teachers and developers who want furniture or props without knowing Unity or Blender.
- Core: pick a template (chair, desk, shelf, board), change size, parts and colors, preview in 3D, export a GLB plus icon plus JSON description that the upload option reads.
- Start from the box-based generator in `Tools/AssetGen`: the same part lists become the app's data format.
- Suggested form: a web app (runs in any browser, no install) with a three.js preview. Later options: text-to-3D or photo-to-3D services for more realistic models.
- Open questions: how realistic the models need to look, and whether the app lives in this repository or its own.
