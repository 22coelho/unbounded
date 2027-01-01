# Imported art

The sky panorama (`Art/Sky/GoldenHour.png`, downscaled to 4096×2048) and the
Road and Grass surfaces (`Art/Textures/`) come from
[github.com/codingedger/car-game](https://github.com/codingedger/car-game),
pinned to commit `4a9dd6200b956ce76a3295c43a8c78e39a37b8fa`: its AllSkyFree sky
set and its ground textures. That repository is GPL-3.0. These files are not
covered by the project's own licence. The Road surface is modified:
`ArtPalette` repaints the painted lines at its left and right edges with the
asphalt beside them, so the texture can repeat along the Track.

The cars are not imported: the scripts in `Tools/cars` model them.
