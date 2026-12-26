// Measured from the original levels with RandomLevelSmoke --paint-study (PAINT_RAW=1), roles from TextureRoleTable.
namespace Spyro.Editor.Core.Generation;

/// <summary>How steep each look's own level still lays its ground (grass, sand, snow) before its slopes are rock: the least
/// upward share of a face's normal (1: level ground, 0.5: 60 degrees) at which more of its natural slopes are ground than
/// rock. A look left out has rock on every slope (<see cref="GroundDress"/>).</summary>
internal static class GroundDressTable
{
    internal static readonly Dictionary<string, double> GroundTo = new(StringComparer.OrdinalIgnoreCase)
    {
        ["artisans"] = 0.35,
        ["clifftown"] = 0.85,
        ["darkhollow"] = 0.35,
        ["drycanyon"] = 0.65,
        ["hauntedtowers"] = 0.93,
        ["peacekeepers"] = 0.93,
        ["stonehill"] = 0.65,
        ["townsquare"] = 0.50,
        ["twilightharbor"] = 0.35,
        ["spyro2:autumnplains"] = 0.50,
        ["spyro2:cloudtemples"] = 0.85,
        ["spyro2:colossus"] = 0.35,
        ["spyro2:crystalglacier"] = 0.35,
        ["spyro2:fracturehills"] = 0.93,
        ["spyro2:glimmer"] = 0.85,
        ["spyro2:hurricos"] = 0.85,
        ["spyro2:idolsprings"] = 0.35,
        ["spyro2:magmacone"] = 0.93,
        ["spyro2:metropolis"] = 0.50,
        ["spyro2:mysticmarsh"] = 0.50,
        ["spyro2:roboticafarms"] = 0.50,
        ["spyro2:scorch"] = 0.75,
        ["spyro2:summerforest"] = 0.35,
        ["spyro2:zephyr"] = 0.85,
        ["yotd:bambooterrace"] = 0.50,
        ["yotd:bentleysoutpost"] = 0.65,
        ["yotd:crawdadfarm"] = 0.93,
        ["yotd:desertruins"] = 0.85,
        ["yotd:enchantedtowers"] = 0.85,
        ["yotd:eveninglakehome"] = 0.93,
        ["yotd:frozenaltars"] = 0.35,
        ["yotd:hauntedtomb"] = 0.93,
        ["yotd:icypeak"] = 0.75,
        ["yotd:lostfleet"] = 0.75,
        ["yotd:midnightmountainhome"] = 0.93,
        ["yotd:sgtbyrdsbase"] = 0.75,
        ["yotd:starfishreef"] = 0.50,
        ["yotd:sunnyvilla"] = 0.35,
        ["yotd:sunrisespringhome"] = 0.65,
    };
}
