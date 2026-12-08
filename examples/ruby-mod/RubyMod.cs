using BlockCircuit;
using BlockCircuit.Api;

namespace RubyMod;

public sealed class Ruby : ModInitializer
{
    public static readonly ContentId RubyBlock = Identifier.Of("ruby", "ruby_block");
    public static readonly ContentId RubyButton = Identifier.Of("ruby", "ruby_button");
    public static readonly ContentId RubyGem = Identifier.Of("ruby", "ruby");

    public void OnInitialize()
    {
        Registry.Register(Registries.ITEM, RubyGem, ItemSettings.Create());
        Registry.Register(Registries.BLOCK, RubyBlock, BlockSettings.Create().Strength(1.2f).LooksLike(Block.RedWool));
        Registry.Register(Registries.BLOCK, RubyButton, BlockSettings.Create().Interactable().LooksLike(Block.RedConcrete));

        // Right click the button to stack a ruby block on top of it.
        UseBlockCallback.EVENT.Register((world, pos, state) =>
            state == RubyButton && world.SetBlockState(pos + new Cell(0, 1, 0), RubyBlock)
                ? ActionResult.SUCCESS : ActionResult.PASS);
    }
}
