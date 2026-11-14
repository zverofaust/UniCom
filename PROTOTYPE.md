# UniCom — Movement prototype 01

This prototype bootstraps automatically when you press Play in the existing `Assets/Scenes/SampleScene.unity`. No scene editing or prefab setup is required.

## Test

1. Pull `main` in GitHub Desktop, then open the Unity project in Unity 6.3.
2. Open `Assets/Scenes/SampleScene.unity` and press Play.
3. You should see a large black groundplate, sparse navigation markers, a light-colored ship with a cyan nose, and a following angled overhead camera.
4. Left-click on the ground to travel there and stop, facing the direction of travel.
5. Left-click and drag from the destination toward the desired final heading, then release. The ship travels to the click location and turns to the specified heading.
6. Hold Shift while issuing commands to queue several waypoints. Right-click to clear queued orders.

This is a **prototype**, not the final movement model: speed and turn rate are fixed, movement is kinematic, the camera follows the ship, and the groundplate is a visual/reference plane rather than a physical space boundary. Drawn freeform paths and multiplayer synchronization are deferred.

The prototype uses Unity's installed Input System package (`UnityEngine.InputSystem`). If Unity reports input-related errors, confirm the Input System package is installed and **Active Input Handling** is set to **Input System Package** or **Both** under Project Settings > Player.
