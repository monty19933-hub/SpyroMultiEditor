// See-through faces (water, glass, glows of levels brought from Spyro 2 and Year of the Dragon), no disc:
// - (no arguments) the source-free checks (Free.cs): the scene's SeeThrough property (JSON, refusals, saves), the
//   compiled faces' see-through bit and order, the texture slot's blend, the pictures' palettes (never drawn, blended,
//   solid texels; distance rows), the importers' see-through textures and merging, and the pins below;
// - --pins: the SHA-256 of reference levels and texture writes made without see-through faces (Pins.cs, public API and
//   reflection only, so it also runs against an earlier Spyro.Editor.Core.dll: the pins were taken from the code before
//   see-through faces existed and must never change).
return args.Length > 0 && args[0] == "--pins" ? Pins.Print() : Free.Run();
