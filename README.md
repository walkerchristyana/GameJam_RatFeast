# Rat Feast (Unity 6 project, v2)

The whole browser game rebuilt as a Unity project. It has the title screen, the story cards, all five chapters in order, and both endings.

## Open it

1. Unzip this folder somewhere, for example `Documents/Unity/RatFeast`.
2. In **Unity Hub** choose **Add → Add project from disk** and pick the `RatFeast` folder (the one with `Assets`, `Packages` and `ProjectSettings` in it). This is the remade build to clarify and had to be re-added to Unity as a project after it got corrupted via adding a new package. This version erases the old version entirely, with the old package.
4. Open it with **Unity 6.3 LTS (6000.3.2f1)**. Newer Unity 6 versions work too.
5. **The first open builds everything.** A progress bar shows "Rat Feast: building models", then "building scenes". It makes about 350 prefabs and 6 scenes, which can take several minutes. When it's done, `00_Title` opens by itself.
6. Press **Play**.

If Unity shows a box about "Active Input Handling", click OK, then close and reopen Unity once.
If the build didn't run (or you want a fresh one), use the menu **Rat Feast → Build Everything**.

## What's in each scene

Open any scene in `Assets/RatFeast/Scenes` and everything is already there, without pressing Play. The world is shown **10 times bigger** than the browser game (Ruby is about 75 cm tall), so it's easy to fly around in the Scene view. Broweser game is on itchio with the orignal copy and test that crashed.

```
World (x10)
  Room          floor, walls, ceiling and trim (one prefab: PF_Room_<chapter>)
  Props         every piece of furniture, each its own prefab, named "Label [id]"
  Lights        the sun and sky light
  Family        Grandpa, Scraps, Crumb... at their starting spots
  Watchers      the cat, the cardboard cat, the shopkeeper, the chef, the exterminator
  Ingredients   thyme, onion, Scotch bonnet... where Ruby finds them
  Gameplay      Ruby's spawn point and "Level data" (the level design: tasks, collision, zones)
Main Camera
Game [RatGame]  levelId says which chapter this scene is
Rat Feast UI    the Cozy UI (prefab PF_RatFeastUI)
EventSystem
```

You can move a family member, watcher or ingredient in the scene and the game uses that spot.

| Scene | What happens |
|---|---|
| 00_Title | Title screen: Continue, New game, Chapters, Settings, Credits |
| 01_ActOne_InsideTheWalls | Story cards, the family hideout, the dare run, Lloyd's shaker |
| 02_TheCornerApartment | Miss Odessa's apartment, the cat and Backfire (the Failed Chef ending is here) |
| 03_TheCornerShop | The shopkeeper, the freezer and the till cable |
| 04_TheRestaurant | The chef and the exterminator |
| 05_TheFeast | Cooking at home, then the happy ending |

## Every model as a prefab

`Assets/RatFeast/Resources/RatFeast/Prefabs`:

- `Characters/Family`: PF_Rat_Grandpa, PF_Rat_Ruby, PF_Rat_Scraps...
- `Characters/Humans`, `Characters/Watchers`: the chef, shopkeeper, exterminator, cat, cardboard cat
- `Ingredients`: PF_Ingredient_Onion, PF_Ingredient_Thyme...
- `Shakers` (each blend's shaker) and `Shakers/Empty` (each shaker type)
- `TinyTreats/<pack>`: every Tiny Treats model
- `Props/<chapter>`: every prop placed in that chapter, and the room shell
- `UI/PF_RatFeastUI`: the whole interface

Every part inside a model has a name ("Head", "Body", "Leg 1", "Block (brown)", "Hour hand"...). Meshes are in `Art/Meshes` (one SM_ file per model) and materials in `Art/Materials` (MAT_ files named by colour).

## The UI

The interface is built from the **Cozy UI Pack** (dobo_ui) with the Fredoka and Nunito fonts. Open `PF_RatFeastUI` and change any picture, colour, text or size, and every scene updates. The layout it was built from is `Assets/RatFeast/Source/UI/RatUILayout.json`. **Rat Feast → Rebuild UI** remakes it from that file, which overwrites your manual changes.

## Controls

WASD walk · Mouse look · Space jump/grab · C crouch · Shift sprint · E use/talk/skip · Q drop · R shaker · Click or F shake · 1-9 or wheel switch blends · Tab tasks + recipe · Esc pause.
Controller: left stick walk, right stick look, A jump, B crouch, X use, Y shaker, RB shake, LB drop, Back tasks, Start pause.

## Menu: Rat Feast

- **Build Everything**: makes all prefabs, meshes, materials, the UI and the six scenes from `Source/Bundles`.
- **Rebuild UI**: remakes only the UI prefab.
- **Rebuild Scenes**: remakes only the scenes. This undoes changes you made in the scenes.
- **Open Title Scene**, **Reset Saved Progress**.

## Scripts

`Assets/RatFeast/Scripts/Game` is the game: `RatGame.cs` is the main loop, and the other `RatGame.*.cs` files are parts of the same class (Player, Watchers, Items, Shaker, Level, Hud, Audio). `Scripts/Core` loads the parts lists (`RatNodes`), the JSON reader and the materials. `Scripts/Editor/RatFeastBuild.cs` is the builder. Every script starts with an ALGORITHM block that explains, step by step, what it does.

## Notes

- Uses Unity's built-in render pipeline (no URP package needed).
- If a room looks too dark or too bright, use Settings → Brightness.
- Progress and the recipe page are saved with PlayerPrefs.
