# Art direction
**APPROVED:** distinct, memorable ship silhouettes, industrial hard sci-fi, restrained greebles, readable at small scale. HD sprite remasters preserve source silhouette, proportions, orientation and unique features. Top-down view; transparent backgrounds for ship assets. Do not generate GIFs unless requested. Commodity icons industrial pictograms, seven categories.

**PROPOSED:** eventual 3D models while preserving planar gameplay; low-poly/1990s textured and other styles explored, final 3D rendering style undecided. Blender/FBX + Unity URP metallic workflow tested previously; verify orientation and scale per asset. Historical turret mount naming belongs to archived conventional combat and is not a current requirement.

Sources: Assets/Resources/Ships and map/commodity artwork; actual asset paths and current roster VERIFY.

**IMPLEMENTED (source; runtime VERIFY):** Player and visible NPC hull sprites and station artwork use softly feathered black contact shadows beneath their rendering layer and above planetary artwork. Shadows scale and rotate with the source artwork; ships match hull visibility and opacity and refit on sprite changes. Station shadows refit when development artwork is swapped. Shared procedural texture, no collider, no physical lighting or simulation changes. Opacity, spread and offset are provisional visual tuning.
