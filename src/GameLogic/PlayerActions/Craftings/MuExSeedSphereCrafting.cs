// <copyright file="MuExSeedSphereCrafting.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Craftings;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// Seed sphere crafting with the MuEx client recipe's material valuation.
/// </summary>
public sealed class MuExSeedSphereCrafting : SeedSphereCrafting
{
    private readonly SimpleCraftingSettings _settings;

    private readonly ItemPriceCalculator _priceCalculator = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="MuExSeedSphereCrafting"/> class.
    /// </summary>
    /// <param name="settings">The settings for the MuEx seed sphere recipe.</param>
    public MuExSeedSphereCrafting(SimpleCraftingSettings settings)
        : base(settings)
    {
        this._settings = settings;
    }

    /// <inheritdoc />
    public override CraftingResult? TryGetRequiredItems(Player player, out IList<CraftingRequiredItemLink> items, out byte successRate)
    {
        var error = base.TryGetRequiredItems(player, out items, out successRate);
        if (error is not null || this._settings.NpcPriceDivisor <= 0)
        {
            return error;
        }

        // MuEx recipe 43 adds the seed and sphere values before dividing. Chaos and Creation are required but
        // excluded from the valuation. Separate division would lose the carry from the two material values.
        var materialValue = items
            .Where(link => link.ItemRequirement.Reference == SeedReference || link.ItemRequirement.Reference == SphereReference)
            .SelectMany(link => link.Items)
            .Sum(item => (long)this._priceCalculator.CalculateFinalBuyingPrice(item));
        var rate = this._settings.SuccessPercent + (materialValue / this._settings.NpcPriceDivisor);
        var cap = this._settings.MaximumSuccessPercent is > 0 and < 100 ? this._settings.MaximumSuccessPercent : 100;
        successRate = (byte)Math.Clamp(rate, 0, cap);
        return null;
    }
}
