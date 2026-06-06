# Tiny Garden

A single-level Unity garden-building prototype for iOS and Android.

## Current Gameplay

- The whole game is in English.
- Players plant seeds on unlocked soil plots.
- Crops do not simply finish by themselves: they grow, need watering, become ready to cut, then must be collected.
- Collected crops go into inventory instead of paying coins immediately.
- Inventory crops age over time and can rot before reaching the market.
- Crops must be listed on the market shelf at a price before they can sell.
- Players can tap market listings to cycle their price. Higher prices sell slower.
- Company contracts can be signed for regular inventory sales at a cheaper fixed price, but they require Broker workers to actually sell.
- Not every plant has a company buyer, so some crops must rely on the market shelf.
- Crops left on the shelf too long rot and disappear.
- Fridge upgrades slow crop rot by extending shelf life.
- Storage has a limited inventory capacity and can be upgraded.
- Watering can be automated with irrigation upgrades, separate from hiring Waterer workers.
- Cutting can be automated with mowing upgrades, separate from hiring Cutter workers.
- Each plant has a prime period. Crops sold during their prime sell faster and pay a bonus.
- The game cycles through planting periods. Starter crops can be planted in every period, while later crops can be period-restricted.
- Some crops sell for a higher price outside their planting season, creating storage and timing strategy.
- Fertilizer can be bought, automatically used on the next planted crop, and sold back as a small trading loop.
- Plant unlocks are time based inside the same level.
- Online play is intentionally much stronger than offline progress.
- Offline time counts at 5% efficiency, so leaving the game closed is only a small helper. Market shelves can still rot while away.
- Workers can be hired with coins:
  - Waterer: waters dry plants.
  - Cutter: cuts mature plants.
  - Collector: collects cut plants.
  - Seller: lists inventory on market shelves.
  - Broker: handles company contract sales.
  - Foreman: improves active growth speed.
  - Botanist: speeds up plant unlocks.
  - Surveyor: reduces the cost of buying new garden land.
- The garden starts small and can expand sideways by buying locked land plots.
- Progress is saved with PlayerPrefs.

## Run

1. Open this folder in Unity Hub.
2. Open `Assets/Scenes/GardenPrototype.unity`.
3. Press Play.

## Next Useful Steps

- Replace the UI-only prototype with sprite-based garden visuals.
- Move plant, worker, land, market, fridge, and fertilizer tuning into ScriptableObjects.
- Add tap feedback, crop animations, sound effects, and mobile safe-area handling.
- Add a reset/debug panel for balancing economy values quickly.
