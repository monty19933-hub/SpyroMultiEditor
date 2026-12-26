using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

public sealed partial class SceneryLibrary
{
    /// <summary>The library with places' pictures added after its own (which keep their numbers): <paramref name="level"/>'s
    /// texture numbers in, the pictures' places in <see cref="Pictures"/> out. A picture of another game is written into the
    /// library's picture folder where it is not there yet.</summary>
    internal sealed class PicturesOf(SceneryLibrary library)
    {
        private readonly List<SceneryPicture> _table = [.. library.Pictures];
        private readonly Dictionary<string, int> _index = library.Pictures.Select((p, i) => (p.Key, i)).ToDictionary(p => p.Key, p => p.i, StringComparer.Ordinal);

        private readonly HashSet<string> _written = new(StringComparer.Ordinal);

        public int Of(PlaceLevel level, int texture)
        {
            string prefix = level.Game switch { SceneryGame.Spyro2 => $"s2:{level.Index}", SceneryGame.YearOfTheDragon => $"s3:{level.Index}", _ => $"s1:{level.Index}" }, key = $"{prefix}:{texture}";
            bool listed = _index.TryGetValue(key, out int at);
            string? file = level.Game switch
            {
                SceneryGame.Spyro2 => $"{PictureFolder}/s2-{level.Index:00}-{texture:000}.png", SceneryGame.YearOfTheDragon => $"{PictureFolder}/s3-{level.Index:00}-{texture:000}.png", _ => null,
            };
            // (The library lists the pictures of pieces it left out too, and writes only the others' files: a listed one may have none.)
            if (_written.Add(key) && file != null && library.Folder is { } folder && Path.Combine(folder, file) is var path && !System.IO.File.Exists(path) && level.Pixels(texture) is { } pixels)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                TerrainTexturePngWriter.WriteRgbaAsync(path, 64, 64, pixels).GetAwaiter().GetResult();
            }
            if (listed) return at;
            _table.Add(new(key, level.Game, level.Level, level.Entry, texture, Average(level, texture)) { File = file });
            return _index[key] = _table.Count - 1;
        }

        public static ColorRgba Average(PlaceLevel level, int texture) => level.Pixels(texture) is { } p ? AverageOf(p) : new ColorRgba(128, 128, 128);

        public SceneryLibrary Library() => new()
        {
            Version = library.Version, Spyro1Levels = library.Spyro1Levels, Spyro2Levels = library.Spyro2Levels, YearOfTheDragonLevels = library.YearOfTheDragonLevels,
            Pictures = _table, Pieces = library.Pieces, Folder = library.Folder,
        };
    }
}
