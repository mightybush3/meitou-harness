using Meitou.Game.Ui;

namespace MeitouHarness;

/// <summary>The "Assemble ..." rows on the menu of a player character that carries a kit.</summary>
internal sealed class KitMenu(KitView shared) : IUiExtension
{
    public string Id => "meitou-harness-kits";

    public void Register(UiRegistration registration) => registration.AddCharacterMenuVerbs(Rows);

    private IEnumerable<UiMenuVerb> Rows(UiMenuContext context)
    {
        try
        {
            var who = context.Target.Id;
            if (!shared.Holders.TryGetValue(who, out var kits)) return [];
            return
            [
                .. kits.Select(kit => new UiMenuVerb(
                    "Assemble " + kit.Name.Replace(" kit", "").ToLowerInvariant(),
                    () => context.Enqueue(new AssembleKitCommand(who, kit.Id) { Tick = context.Tick }))),
            ];
        }
        catch
        {
            return []; // A menu row must never throw into the interface.
        }
    }
}
