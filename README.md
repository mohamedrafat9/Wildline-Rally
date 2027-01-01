# WILDLINE RALLY

A two-player split-screen race across timber causeways in a deep forest and carved sandstone roads in the open desert. Race on a shared keyboard, choose a left or right launch pad at each gap, and pass every checkpoint in order. The empty center lane drops away.

## Play in Unity

Open the repository root in Unity Hub using Unity 2022.3.62f3. Open `Assets/Scenes/MainMenu.unity` and press **Play**. Select a course with the arrow keys and Enter or use the mouse. Press Esc to pause or return.

| Action | Left player | Right player |
|---|---|---|
| Accelerate | W | Up |
| Brake or reverse | S | Down |
| Steer | A and D | Left and Right |
| Drift while steering | Left Shift | Right Shift |
| Reset to checkpoint | R | Backspace |

## Courses

**Canopy Run (SkyRoads 3-3)** is the easier forest course, with five checkpoints across 600 metres. Choose a landing lane before the alternating jumps and aim for either opening in each twin tunnel.

**Red Mesa Run (SkyRoads 8-1)** is the harder desert course, with three checkpoints over 600 metres. Pick a side launch through the alternating speed tiles, then time the double jump and clear the mesa arches.

| Road sign | Effect |
|---|---|
| Cyan double chevron | Temporary acceleration |
| Amber launch arrows | Jump across the gap |
| Red minus | Temporary slowdown |
| Green shield | Clear a slowdown and block one slow tile within five seconds |

## Build

The project uses Unity's built-in render pipeline. **Wildline Rally → Check project** validates the three scenes, models, cameras, tiles, sound clips and shaders. **Wildline Rally → Build Windows player** produces a local 64-bit build at `Windows/WildlineRally.exe`.

## Art and sound

- [Apex GT and Apex RS credits](Documentation/VehicleCredits.md) cover both adaptations of Eric Chadwick's [Car Concept](https://github.com/KhronosGroup/glTF-Sample-Assets/tree/main/Models/CarConcept), © 2024 Darmstadt Graphics Group GmbH, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- The track uses Rob Tuytel's [Asphalt 02](https://polyhaven.com/a/asphalt_02) from Poly Haven, under [CC0](https://creativecommons.org/publicdomain/zero/1.0/).
- [Racing Sans One](https://github.com/google/fonts/tree/main/ofl/racingsansone) by Impallari Type is included with its [SIL Open Font License](Assets/StreamingAssets/RacingSansOne-OFL.txt).
- The road, gate, tunnel, tile, forest and desert meshes are original designs. The menu poster is generated in the game at runtime. The engine, pickup and impact effects use OpenAI Sound.
