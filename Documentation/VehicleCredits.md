# Slipstream sports cars

**Apex GT** and **Apex RS** adapt [Car Concept](https://github.com/KhronosGroup/glTF-Sample-Assets/tree/main/Models/CarConcept) by Eric Chadwick, © 2024 Darmstadt Graphics Group GmbH. The original model and textures, and these mesh adaptations, are available under [Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/). [Download the original GLB](https://raw.githubusercontent.com/KhronosGroup/glTF-Sample-Assets/main/Models/CarConcept/glTF-Binary/CarConcept.glb).

Car Concept was based on [Concept Car 004](https://sketchfab.com/3d-models/free-concept-car-004-public-domain-cc0-4cba124633eb494eadc3bb0c4660ad7e) by Unity Fan, released under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). The source publisher and artists do not endorse this project.

## Changes for Slipstream

Both versions use a static exterior with straightened front wheels, adjusted dimensions, a centered ground pivot and one combined mesh. The cockpit, wiper blades, license plate and original branding textures were omitted. The model retains its authored surface normals. Material IDs and samples from the original ambient occlusion map are stored in vertex UVs. The RS adds a swept rear wing with a central brake light, changes the wheel finish and extends the body color to the roof and lower door panels.

## Import notes

| Model | Triangles | Width × height × length |
| --- | ---: | --- |
| ApexGT.obj | 148,462 | 1.98 × 1.160 × 4.40 m |
| ApexRS.obj | 148,774 | 1.98 × 1.351 × 4.40 m |

Both OBJ files face +Z with Y up and ground at zero. Use unit scale, imported normals, Auto or 32-bit mesh indices and the car shader. There is one object per file with no external material or texture dependencies. The body and tinted windows use two-sided surfaces.

The integer part of U × 10 identifies the finish. V carries vertex ambient occlusion, where 1 is unoccluded.

| ID | Finish |
| ---: | --- |
| 0 | Body paint |
| 1 | Dark metallic accents |
| 2 | Window glass |
| 3 | Black trim and mechanical parts |
| 4 | Headlights |
| 5 | Brake lights |
| 6 | Amber signals |
| 7 | Tire rubber |
| 8 | Silver alloy |
| 9 | Brake calipers |

