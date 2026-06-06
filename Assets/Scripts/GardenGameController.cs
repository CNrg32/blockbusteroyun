using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class GardenGameController : MonoBehaviour
{
    private const int MaxPlotCount = 24;
    private const int StartingPlotCount = 9;
    private const int MaxMarketSlots = 8;
    private const string SaveKey = "TinyGardenIdle.Save.v4";
    private const string OfflineMessageKey = "TinyGardenIdle.OfflineMessage";
    private const float AutoSaveSeconds = 10f;
    private const float OfflineEfficiency = 0.05f;
    private const float PeriodSeconds = 90f;
    private const int AllPeriods = 1 | 2 | 4 | 8;

    private readonly List<PlantDef> plants = new List<PlantDef>();
    private readonly List<WorkerDef> workers = new List<WorkerDef>();
    private readonly PlotState[] plots = new PlotState[MaxPlotCount];
    private readonly MarketListing[] marketListings = new MarketListing[MaxMarketSlots];
    private readonly Dictionary<string, int> workerCounts = new Dictionary<string, int>();
    private readonly Dictionary<string, float> workerTimers = new Dictionary<string, float>();
    private readonly List<Button> plotButtons = new List<Button>();
    private readonly List<Button> plantButtons = new List<Button>();
    private readonly List<Button> workerButtons = new List<Button>();
    private readonly List<Button> inventoryButtons = new List<Button>();
    private readonly List<Button> marketButtons = new List<Button>();

    private float coins = 110f;
    private float elapsed;
    private float saveTimer;
    private int selectedPlantIndex = -1;
    private int unlockedPlotCount = StartingPlotCount;
    private int fertilizerStock;
    private int fertilizerMarketStock;
    private int fridgeLevel;
    private int storageLevel;
    private int irrigationLevel;
    private float irrigationTimer;
    private int mowingLevel;
    private float mowingTimer;
    private float companyContractTimer;
    private Text statusText;
    private Text selectedPlantText;
    private Text offlineText;
    private Button buyFertilizerButton;
    private Button sellFertilizerButton;
    private Button buyFridgeButton;
    private Button buyStorageButton;
    private Button buyIrrigationButton;
    private Button buyMowingButton;
    private Button signCompanyContractButton;

    private float unlockSpeedMultiplier
    {
        get { return 1f + GetWorkerCount("botanist") * 0.10f; }
    }

    private float growthSpeedMultiplier
    {
        get { return 1f + GetWorkerCount("foreman") * 0.06f; }
    }

    private float shelfLifeMultiplier
    {
        get { return 1f + fridgeLevel * 0.45f; }
    }

    private int storageCapacity
    {
        get { return 12 + storageLevel * 8; }
    }

    private int currentPeriodIndex
    {
        get { return Mathf.FloorToInt(elapsed / PeriodSeconds) % 4; }
    }

    private void Awake()
    {
        Application.targetFrameRate = 60;
        CreateData();

        for (var i = 0; i < plots.Length; i++)
        {
            plots[i] = new PlotState();
        }

        for (var i = 0; i < marketListings.Length; i++)
        {
            marketListings[i] = new MarketListing();
        }

        LoadGame();
    }

    private void Start()
    {
        BuildInterface();
        RefreshAll();
    }

    private void Update()
    {
        TickGame(Time.deltaTime, false);
        saveTimer += Time.deltaTime;
        if (saveTimer >= AutoSaveSeconds)
        {
            saveTimer = 0f;
            SaveGame();
        }

        RefreshAll();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            SaveGame();
        }
    }

    private void OnApplicationQuit()
    {
        SaveGame();
    }

    private void CreateData()
    {
        plants.Add(new PlantDef("Lettuce", "Starter crop, all periods", 0f, 8f, 10f, 18f, 7f, 55f, 10f, 28f, 0.9f, AllPeriods, false, 1f, true));
        plants.Add(new PlantDef("Daisy", "Starter crop, all periods", 40f, 24f, 20f, 48f, 9f, 70f, 14f, 38f, 0.8f, AllPeriods, false, 1f, false));
        plants.Add(new PlantDef("Strawberry", "Warm period crop", 90f, 55f, 34f, 120f, 12f, 85f, 18f, 48f, 0.72f, 1 | 2, true, 1.45f, true));
        plants.Add(new PlantDef("Lavender", "Dry period crop", 170f, 120f, 58f, 260f, 16f, 105f, 24f, 62f, 0.62f, 2 | 4, true, 1.35f, true));
        plants.Add(new PlantDef("Golden Rose", "Rare late crop", 300f, 260f, 90f, 650f, 22f, 130f, 30f, 80f, 0.48f, 4 | 8, true, 1.6f, false));

        workers.Add(new WorkerDef("waterer", "Waterer", "Waters dry plants", 70f, 1.52f, 4.5f));
        workers.Add(new WorkerDef("cutter", "Cutter", "Cuts mature plants", 115f, 1.58f, 5.2f));
        workers.Add(new WorkerDef("collector", "Collector", "Collects cut plants", 145f, 1.62f, 5.8f));
        workers.Add(new WorkerDef("seller", "Seller", "Maintains market stalls", 190f, 1.68f, 6.2f));
        workers.Add(new WorkerDef("broker", "Broker", "Handles company contract sales", 240f, 1.74f, 0f));
        workers.Add(new WorkerDef("foreman", "Foreman", "Improves active growth", 230f, 1.72f, 0f));
        workers.Add(new WorkerDef("botanist", "Botanist", "Unlocks plants sooner", 300f, 1.82f, 0f));
        workers.Add(new WorkerDef("surveyor", "Surveyor", "Reduces land prices", 380f, 1.9f, 0f));

        foreach (var worker in workers)
        {
            workerCounts[worker.Id] = 0;
            workerTimers[worker.Id] = 0f;
        }
    }

    private void TickGame(float dt, bool offline)
    {
        var effectiveDt = offline ? dt * OfflineEfficiency : dt;
        elapsed += effectiveDt * unlockSpeedMultiplier;

        for (var i = 0; i < unlockedPlotCount; i++)
        {
            TickPlot(plots[i], effectiveDt);
        }

        TickInventory(effectiveDt);
        TickMarket(effectiveDt);
        TickCompanyContracts(effectiveDt);
        TickIrrigation(effectiveDt);
        TickMowing(effectiveDt);
        TickWorker("waterer", effectiveDt, TryAutoWater);
        TickWorker("cutter", effectiveDt, TryAutoCut);
        TickWorker("collector", effectiveDt, TryAutoCollect);
        TickWorker("seller", effectiveDt, TryAutoListInventory);
    }

    private void TickPlot(PlotState plot, float dt)
    {
        if (plot.PlantIndex < 0 || plot.Stage != PlantStage.Growing)
        {
            return;
        }

        var plant = plants[plot.PlantIndex];
        plot.TimeUntilWater -= dt;
        if (plot.TimeUntilWater <= 0f)
        {
            plot.Stage = PlantStage.NeedsWater;
            plot.TimeUntilWater = 0f;
            return;
        }

        var fertilized = plot.Fertilized ? 1.45f : 1f;
        plot.Growth += dt * growthSpeedMultiplier * fertilized;
        if (plot.Growth >= plant.GrowSeconds)
        {
            plot.Growth = plant.GrowSeconds;
            plot.Stage = PlantStage.ReadyToCut;
        }
    }

    private void TickMarket(float dt)
    {
        for (var i = 0; i < marketListings.Length; i++)
        {
            var listing = marketListings[i];
            if (listing.PlantIndex < 0 || listing.Quantity <= 0)
            {
                continue;
            }

            var plant = plants[listing.PlantIndex];
            listing.Age += dt;
            listing.SellTimer += dt * GetSaleChanceMultiplier(listing, plant);

            if (listing.Age >= plant.ShelfLifeSeconds * shelfLifeMultiplier)
            {
                listing.Quantity--;
                listing.Age = 0f;
                listing.SellTimer = 0f;
                if (listing.Quantity <= 0)
                {
                    listing.Clear();
                }
                continue;
            }

            if (listing.SellTimer >= 18f)
            {
                listing.SellTimer = 0f;
                listing.Quantity--;
                coins += listing.Price * GetPrimeSaleMultiplier(listing.Age, plant) * GetOffSeasonSaleMultiplier(plant);
                if (listing.Quantity <= 0)
                {
                    listing.Clear();
                }
            }
        }
    }

    private void TickCompanyContracts(float dt)
    {
        if (GetWorkerCount("broker") <= 0)
        {
            return;
        }

        companyContractTimer += dt;
        while (companyContractTimer >= 14f)
        {
            companyContractTimer -= 14f;
            if (!TryCompanyContractSale())
            {
                break;
            }
        }
    }

    private bool TryCompanyContractSale()
    {
        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (!plant.CompanyContractActive || plant.Inventory <= 0)
            {
                continue;
            }

            plant.Inventory--;
            plant.InventoryAge = plant.Inventory > 0 ? plant.InventoryAge : 0f;
            coins += GetCompanyContractPrice(plant);
            return true;
        }

        return false;
    }

    private void TickIrrigation(float dt)
    {
        if (irrigationLevel <= 0)
        {
            return;
        }

        irrigationTimer += dt * irrigationLevel;
        var interval = Mathf.Max(1.5f, 9f - irrigationLevel * 0.8f);
        while (irrigationTimer >= interval)
        {
            irrigationTimer -= interval;
            if (!TryAutoWater())
            {
                break;
            }
        }
    }

    private void TickMowing(float dt)
    {
        if (mowingLevel <= 0)
        {
            return;
        }

        mowingTimer += dt * mowingLevel;
        var interval = Mathf.Max(1.5f, 10f - mowingLevel * 0.8f);
        while (mowingTimer >= interval)
        {
            mowingTimer -= interval;
            if (!TryAutoCut())
            {
                break;
            }
        }
    }

    private void TickInventory(float dt)
    {
        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (plant.Inventory <= 0)
            {
                plant.InventoryAge = 0f;
                continue;
            }

            plant.InventoryAge += dt;
            if (plant.InventoryAge >= plant.ShelfLifeSeconds * shelfLifeMultiplier)
            {
                plant.Inventory--;
                plant.InventoryAge = plant.Inventory > 0 ? plant.ShelfLifeSeconds * shelfLifeMultiplier * 0.65f : 0f;
            }
        }
    }

    private float GetSaleChanceMultiplier(MarketListing listing, PlantDef plant)
    {
        var fairPrice = Mathf.Max(1f, plant.BaseMarketPrice);
        var priceRatio = listing.Price / fairPrice;
        var pricePenalty = Mathf.Clamp(1.35f - priceRatio * plant.PriceSensitivity, 0.25f, 1.35f);
        var primeBonus = IsPrimeAge(listing.Age, plant) ? 0.35f : 0f;
        return pricePenalty + primeBonus + GetWorkerCount("seller") * 0.04f;
    }

    private float GetPrimeSaleMultiplier(float age, PlantDef plant)
    {
        return IsPrimeAge(age, plant) ? 1.25f : 1f;
    }

    private float GetOffSeasonSaleMultiplier(PlantDef plant)
    {
        if (!plant.HasOffSeasonPremium || IsPlantAvailableInCurrentPeriod(plant))
        {
            return 1f;
        }

        return plant.OffSeasonPriceMultiplier;
    }

    private bool IsPrimeAge(float age, PlantDef plant)
    {
        return age >= plant.PrimeStartSeconds && age <= plant.PrimeEndSeconds;
    }

    private void TickWorker(string workerId, float dt, Func<bool> action)
    {
        var count = GetWorkerCount(workerId);
        if (count <= 0)
        {
            return;
        }

        workerTimers[workerId] += dt * count;
        var interval = GetWorkerInterval(workerId);
        while (workerTimers[workerId] >= interval)
        {
            workerTimers[workerId] -= interval;
            if (!action())
            {
                break;
            }
        }
    }

    private bool TryAutoWater()
    {
        for (var i = 0; i < unlockedPlotCount; i++)
        {
            if (plots[i].Stage == PlantStage.NeedsWater)
            {
                WaterPlot(plots[i]);
                return true;
            }
        }

        return false;
    }

    private bool TryAutoCut()
    {
        for (var i = 0; i < unlockedPlotCount; i++)
        {
            if (plots[i].Stage == PlantStage.ReadyToCut)
            {
                CutPlot(plots[i]);
                return true;
            }
        }

        return false;
    }

    private bool TryAutoCollect()
    {
        for (var i = 0; i < unlockedPlotCount; i++)
        {
            if (plots[i].Stage == PlantStage.ReadyToCollect)
            {
                CollectPlot(plots[i]);
                return true;
            }
        }

        return false;
    }

    private bool TryAutoListInventory()
    {
        for (var i = 0; i < plants.Count; i++)
        {
            if (plants[i].Inventory > 0 && TryListOnePlant(i))
            {
                return true;
            }
        }

        return false;
    }

    private void BuildInterface()
    {
        EnsureEventSystem();

        var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;

        var root = CreatePanel(canvas.transform, "Root", new Color(0.92f, 0.98f, 0.91f));
        Stretch(root.GetComponent<RectTransform>());

        var title = CreateText(root.transform, "Tiny Garden Market", 42, FontStyle.Bold, new Color(0.13f, 0.22f, 0.14f));
        SetRect(title.rectTransform, new Vector2(40, -18), new Vector2(-40, -84), new Vector2(0, 1), new Vector2(1, 1));

        statusText = CreateText(root.transform, "", 22, FontStyle.Bold, new Color(0.17f, 0.25f, 0.19f));
        statusText.alignment = TextAnchor.MiddleLeft;
        SetRect(statusText.rectTransform, new Vector2(42, -86), new Vector2(-42, -134), new Vector2(0, 1), new Vector2(1, 1));

        selectedPlantText = CreateText(root.transform, "", 18, FontStyle.Normal, new Color(0.24f, 0.34f, 0.25f));
        selectedPlantText.alignment = TextAnchor.MiddleLeft;
        SetRect(selectedPlantText.rectTransform, new Vector2(42, -132), new Vector2(-42, -170), new Vector2(0, 1), new Vector2(1, 1));

        offlineText = CreateText(root.transform, "", 16, FontStyle.Bold, new Color(0.22f, 0.36f, 0.52f));
        offlineText.alignment = TextAnchor.MiddleLeft;
        SetRect(offlineText.rectTransform, new Vector2(42, -168), new Vector2(-42, -200), new Vector2(0, 1), new Vector2(1, 1));

        var garden = CreateGrid(root.transform, "GardenGrid", 4, new Vector2(10, 10), new Vector2(236, 62));
        SetRect(garden.GetComponent<RectTransform>(), new Vector2(40, -210), new Vector2(-40, -605), new Vector2(0, 1), new Vector2(1, 1));
        for (var i = 0; i < MaxPlotCount; i++)
        {
            var index = i;
            var button = CreateButton(garden.transform, "Soil", new Color(0.64f, 0.48f, 0.32f));
            button.onClick.AddListener(delegate { OnPlotPressed(index); });
            plotButtons.Add(button);
        }

        CreateSection(root.transform, "Plants", -615, -648);
        var plantList = CreateGrid(root.transform, "PlantShop", 1, new Vector2(8, 8), new Vector2(1000, 38));
        SetRect(plantList.GetComponent<RectTransform>(), new Vector2(40, -652), new Vector2(-40, -855), new Vector2(0, 1), new Vector2(1, 1));
        for (var i = 0; i < plants.Count; i++)
        {
            var index = i;
            var button = CreateButton(plantList.transform, "", new Color(0.50f, 0.70f, 0.44f));
            button.onClick.AddListener(delegate { SelectPlant(index); });
            plantButtons.Add(button);
        }

        CreateSection(root.transform, "Inventory", -862, -895);
        var inventoryList = CreateGrid(root.transform, "InventoryList", 1, new Vector2(8, 8), new Vector2(1000, 36));
        SetRect(inventoryList.GetComponent<RectTransform>(), new Vector2(40, -900), new Vector2(-40, -1090), new Vector2(0, 1), new Vector2(1, 1));
        for (var i = 0; i < plants.Count; i++)
        {
            var index = i;
            var button = CreateButton(inventoryList.transform, "", new Color(0.58f, 0.64f, 0.43f));
            button.onClick.AddListener(delegate { TryListOnePlant(index); SaveGame(); });
            inventoryButtons.Add(button);
        }

        CreateSection(root.transform, "Market Shelf", -1095, -1128);
        var marketList = CreateGrid(root.transform, "MarketShelf", 2, new Vector2(8, 8), new Vector2(490, 42));
        SetRect(marketList.GetComponent<RectTransform>(), new Vector2(40, -1132), new Vector2(-40, -1325), new Vector2(0, 1), new Vector2(1, 1));
        for (var i = 0; i < MaxMarketSlots; i++)
        {
            var index = i;
            var button = CreateButton(marketList.transform, "", new Color(0.68f, 0.56f, 0.39f));
            button.onClick.AddListener(delegate { RaiseListingPrice(index); SaveGame(); });
            marketButtons.Add(button);
        }

        CreateSection(root.transform, "Fertilizer / Upgrades", -1330, -1363);
        buyFertilizerButton = CreateButton(root.transform, "", new Color(0.52f, 0.44f, 0.31f));
        SetRect(buyFertilizerButton.GetComponent<RectTransform>(), new Vector2(40, -1370), new Vector2(-560, -1420), new Vector2(0, 1), new Vector2(1, 1));
        buyFertilizerButton.onClick.AddListener(BuyFertilizer);

        sellFertilizerButton = CreateButton(root.transform, "", new Color(0.60f, 0.48f, 0.36f));
        SetRect(sellFertilizerButton.GetComponent<RectTransform>(), new Vector2(540, -1370), new Vector2(-40, -1420), new Vector2(0, 1), new Vector2(1, 1));
        sellFertilizerButton.onClick.AddListener(SellFertilizer);

        buyFridgeButton = CreateButton(root.transform, "", new Color(0.42f, 0.62f, 0.70f));
        SetRect(buyFridgeButton.GetComponent<RectTransform>(), new Vector2(40, -1428), new Vector2(-40, -1480), new Vector2(0, 1), new Vector2(1, 1));
        buyFridgeButton.onClick.AddListener(BuyFridge);

        buyStorageButton = CreateButton(root.transform, "", new Color(0.46f, 0.52f, 0.64f));
        SetRect(buyStorageButton.GetComponent<RectTransform>(), new Vector2(40, -1486), new Vector2(-40, -1538), new Vector2(0, 1), new Vector2(1, 1));
        buyStorageButton.onClick.AddListener(BuyStorage);

        buyIrrigationButton = CreateButton(root.transform, "", new Color(0.34f, 0.58f, 0.76f));
        SetRect(buyIrrigationButton.GetComponent<RectTransform>(), new Vector2(40, -1544), new Vector2(-40, -1596), new Vector2(0, 1), new Vector2(1, 1));
        buyIrrigationButton.onClick.AddListener(BuyIrrigation);

        buyMowingButton = CreateButton(root.transform, "", new Color(0.58f, 0.56f, 0.34f));
        SetRect(buyMowingButton.GetComponent<RectTransform>(), new Vector2(40, -1602), new Vector2(-40, -1654), new Vector2(0, 1), new Vector2(1, 1));
        buyMowingButton.onClick.AddListener(BuyMowing);

        signCompanyContractButton = CreateButton(root.transform, "", new Color(0.38f, 0.50f, 0.44f));
        SetRect(signCompanyContractButton.GetComponent<RectTransform>(), new Vector2(40, -1660), new Vector2(-40, -1712), new Vector2(0, 1), new Vector2(1, 1));
        signCompanyContractButton.onClick.AddListener(SignNextCompanyContract);

        CreateSection(root.transform, "Workers", -1716, -1748);
        var workerList = CreateGrid(root.transform, "WorkerShop", 1, new Vector2(8, 8), new Vector2(1000, 36));
        SetRect(workerList.GetComponent<RectTransform>(), new Vector2(40, -1752), new Vector2(-40, -1908), new Vector2(0, 1), new Vector2(1, 1));
        for (var i = 0; i < workers.Count; i++)
        {
            var index = i;
            var button = CreateButton(workerList.transform, "", new Color(0.46f, 0.58f, 0.76f));
            button.onClick.AddListener(delegate { BuyWorker(index); });
            workerButtons.Add(button);
        }
    }

    private void CreateSection(Transform root, string title, float top, float bottom)
    {
        var label = CreateText(root, title, 23, FontStyle.Bold, new Color(0.13f, 0.22f, 0.14f));
        label.alignment = TextAnchor.MiddleLeft;
        SetRect(label.rectTransform, new Vector2(42, top), new Vector2(-42, bottom), new Vector2(0, 1), new Vector2(1, 1));
    }

    private void OnPlotPressed(int index)
    {
        if (index >= unlockedPlotCount)
        {
            TryBuyLand(index);
            return;
        }

        var plot = plots[index];
        if (plot.PlantIndex < 0)
        {
            PlantSelectedSeed(plot);
        }
        else if (plot.Stage == PlantStage.NeedsWater)
        {
            WaterPlot(plot);
        }
        else if (plot.Stage == PlantStage.ReadyToCut)
        {
            CutPlot(plot);
        }
        else if (plot.Stage == PlantStage.ReadyToCollect)
        {
            CollectPlot(plot);
        }

        SaveGame();
    }

    private void PlantSelectedSeed(PlotState plot)
    {
        if (selectedPlantIndex < 0 || !CanPlantNow(selectedPlantIndex))
        {
            return;
        }

        var plant = plants[selectedPlantIndex];
        if (coins < plant.SeedCost)
        {
            return;
        }

        coins -= plant.SeedCost;
        plot.PlantIndex = selectedPlantIndex;
        plot.Growth = 0f;
        plot.Stage = PlantStage.Growing;
        plot.TimeUntilWater = plant.WaterIntervalSeconds;
        plot.Fertilized = fertilizerStock > 0;
        if (plot.Fertilized)
        {
            fertilizerStock--;
        }
    }

    private void WaterPlot(PlotState plot)
    {
        if (plot.PlantIndex < 0)
        {
            return;
        }

        plot.Stage = PlantStage.Growing;
        plot.TimeUntilWater = plants[plot.PlantIndex].WaterIntervalSeconds;
    }

    private void CutPlot(PlotState plot)
    {
        if (plot.PlantIndex >= 0)
        {
            plot.Stage = PlantStage.ReadyToCollect;
        }
    }

    private void CollectPlot(PlotState plot)
    {
        if (plot.PlantIndex < 0)
        {
            return;
        }

        if (GetInventoryCount() >= storageCapacity)
        {
            return;
        }

        plants[plot.PlantIndex].Inventory++;
        plants[plot.PlantIndex].InventoryAge = plants[plot.PlantIndex].Inventory <= 1
            ? 0f
            : plants[plot.PlantIndex].InventoryAge * (plants[plot.PlantIndex].Inventory - 1) / plants[plot.PlantIndex].Inventory;
        plot.PlantIndex = -1;
        plot.Growth = 0f;
        plot.TimeUntilWater = 0f;
        plot.Fertilized = false;
        plot.Stage = PlantStage.Empty;
    }

    private void SelectPlant(int index)
    {
        if (IsPlantUnlocked(index))
        {
            selectedPlantIndex = index;
        }
    }

    private bool TryListOnePlant(int plantIndex)
    {
        if (plantIndex < 0 || plantIndex >= plants.Count || plants[plantIndex].Inventory <= 0)
        {
            return false;
        }

        var slot = FindMarketSlotFor(plantIndex);
        if (slot < 0)
        {
            return false;
        }

        var listing = marketListings[slot];
        var inventoryAge = plants[plantIndex].InventoryAge;
        plants[plantIndex].Inventory--;
        if (listing.PlantIndex < 0)
        {
            listing.PlantIndex = plantIndex;
            listing.Price = plants[plantIndex].BaseMarketPrice;
            listing.Age = inventoryAge;
            listing.SellTimer = 0f;
        }
        else
        {
            listing.Age = (listing.Age * listing.Quantity + inventoryAge) / (listing.Quantity + 1);
        }

        listing.Quantity++;
        return true;
    }

    private int FindMarketSlotFor(int plantIndex)
    {
        for (var i = 0; i < marketListings.Length; i++)
        {
            if (marketListings[i].PlantIndex == plantIndex)
            {
                return i;
            }
        }

        for (var i = 0; i < marketListings.Length; i++)
        {
            if (marketListings[i].PlantIndex < 0)
            {
                return i;
            }
        }

        return -1;
    }

    private void RaiseListingPrice(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= marketListings.Length)
        {
            return;
        }

        var listing = marketListings[slotIndex];
        if (listing.PlantIndex < 0)
        {
            return;
        }

        var plant = plants[listing.PlantIndex];
        listing.Price += Mathf.Max(1f, Mathf.Ceil(plant.BaseMarketPrice * 0.10f));
        if (listing.Price > plant.BaseMarketPrice * 1.8f)
        {
            listing.Price = Mathf.Ceil(plant.BaseMarketPrice * 0.8f);
        }
    }

    private void BuyFertilizer()
    {
        var cost = GetFertilizerBuyPrice();
        if (coins < cost)
        {
            return;
        }

        coins -= cost;
        fertilizerStock++;
        SaveGame();
    }

    private void SellFertilizer()
    {
        if (fertilizerStock <= 0)
        {
            return;
        }

        fertilizerStock--;
        fertilizerMarketStock++;
        coins += GetFertilizerSellPrice();
        SaveGame();
    }

    private void BuyFridge()
    {
        var cost = GetFridgeCost();
        if (coins < cost)
        {
            return;
        }

        coins -= cost;
        fridgeLevel++;
        SaveGame();
    }

    private void BuyStorage()
    {
        var cost = GetStorageCost();
        if (coins < cost)
        {
            return;
        }

        coins -= cost;
        storageLevel++;
        SaveGame();
    }

    private void BuyIrrigation()
    {
        var cost = GetIrrigationCost();
        if (coins < cost)
        {
            return;
        }

        coins -= cost;
        irrigationLevel++;
        SaveGame();
    }

    private void BuyMowing()
    {
        var cost = GetMowingCost();
        if (coins < cost)
        {
            return;
        }

        coins -= cost;
        mowingLevel++;
        SaveGame();
    }

    private void SignNextCompanyContract()
    {
        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (plant.CompanyContractActive || !plant.CompanyContractAvailable || !IsPlantUnlocked(i))
            {
                continue;
            }

            var cost = GetCompanyContractCost(plant);
            if (coins < cost)
            {
                return;
            }

            coins -= cost;
            plant.CompanyContractActive = true;
            SaveGame();
            return;
        }
    }

    private void TryBuyLand(int index)
    {
        if (index != unlockedPlotCount || unlockedPlotCount >= MaxPlotCount)
        {
            return;
        }

        var cost = GetLandCost();
        if (coins < cost)
        {
            return;
        }

        coins -= cost;
        unlockedPlotCount++;
        SaveGame();
    }

    private void BuyWorker(int index)
    {
        var worker = workers[index];
        var cost = GetWorkerCost(worker);
        if (coins < cost)
        {
            return;
        }

        coins -= cost;
        workerCounts[worker.Id]++;
        SaveGame();
    }

    private bool IsPlantUnlocked(int index)
    {
        return elapsed >= plants[index].UnlockAfterSeconds;
    }

    private bool CanPlantNow(int index)
    {
        return IsPlantUnlocked(index) && IsPlantAvailableInCurrentPeriod(plants[index]);
    }

    private bool IsPlantAvailableInCurrentPeriod(PlantDef plant)
    {
        var bit = 1 << currentPeriodIndex;
        return (plant.PeriodMask & bit) != 0;
    }

    private string GetCurrentPeriodName()
    {
        return GetPeriodName(currentPeriodIndex);
    }

    private string GetPeriodName(int index)
    {
        if (index == 0)
        {
            return "Spring";
        }

        if (index == 1)
        {
            return "Summer";
        }

        if (index == 2)
        {
            return "Autumn";
        }

        return "Winter";
    }

    private string GetPeriodText(PlantDef plant)
    {
        if (plant.PeriodMask == AllPeriods)
        {
            return "All periods";
        }

        var text = "";
        for (var i = 0; i < 4; i++)
        {
            if ((plant.PeriodMask & (1 << i)) == 0)
            {
                continue;
            }

            if (text.Length > 0)
            {
                text += "/";
            }

            text += GetPeriodName(i);
        }

        return text;
    }

    private string GetOffSeasonText(PlantDef plant)
    {
        if (!plant.HasOffSeasonPremium)
        {
            return "";
        }

        return " | Off-season +" + Mathf.RoundToInt((plant.OffSeasonPriceMultiplier - 1f) * 100f) + "%";
    }

    private int GetWorkerCount(string id)
    {
        int count;
        return workerCounts.TryGetValue(id, out count) ? count : 0;
    }

    private float GetWorkerInterval(string workerId)
    {
        for (var i = 0; i < workers.Count; i++)
        {
            if (workers[i].Id == workerId)
            {
                return workers[i].ActionIntervalSeconds;
            }
        }

        return 999f;
    }

    private float GetWorkerCost(WorkerDef worker)
    {
        return Mathf.Ceil(worker.BaseCost * Mathf.Pow(worker.CostMultiplier, GetWorkerCount(worker.Id)));
    }

    private float GetLandCost()
    {
        var bought = unlockedPlotCount - StartingPlotCount;
        var discount = Mathf.Clamp01(GetWorkerCount("surveyor") * 0.06f);
        return Mathf.Ceil(180f * Mathf.Pow(1.42f, bought) * (1f - discount));
    }

    private float GetFertilizerBuyPrice()
    {
        return 26f + fertilizerStock * 2f;
    }

    private float GetFertilizerSellPrice()
    {
        return 18f + fertilizerMarketStock * 3f;
    }

    private float GetFridgeCost()
    {
        return Mathf.Ceil(240f * Mathf.Pow(1.7f, fridgeLevel));
    }

    private float GetStorageCost()
    {
        return Mathf.Ceil(180f * Mathf.Pow(1.65f, storageLevel));
    }

    private float GetIrrigationCost()
    {
        return Mathf.Ceil(220f * Mathf.Pow(1.72f, irrigationLevel));
    }

    private float GetMowingCost()
    {
        return Mathf.Ceil(260f * Mathf.Pow(1.74f, mowingLevel));
    }

    private float GetCompanyContractCost(PlantDef plant)
    {
        return Mathf.Ceil(plant.BaseMarketPrice * 7f);
    }

    private float GetCompanyContractPrice(PlantDef plant)
    {
        return Mathf.Ceil(plant.BaseMarketPrice * 0.65f);
    }

    private int GetCompanyContractCount()
    {
        var count = 0;
        for (var i = 0; i < plants.Count; i++)
        {
            if (plants[i].CompanyContractActive)
            {
                count++;
            }
        }

        return count;
    }

    private PlantDef GetNextCompanyContractPlant()
    {
        for (var i = 0; i < plants.Count; i++)
        {
            if (!plants[i].CompanyContractActive && plants[i].CompanyContractAvailable && IsPlantUnlocked(i))
            {
                return plants[i];
            }
        }

        return null;
    }

    private int GetInventoryCount()
    {
        var count = 0;
        for (var i = 0; i < plants.Count; i++)
        {
            count += plants[i].Inventory;
        }

        return count;
    }

    private void RefreshAll()
    {
        statusText.text = "Coins: " + Mathf.FloorToInt(coins)
            + "    Garden: " + unlockedPlotCount + "/" + MaxPlotCount
            + "    Period: " + GetCurrentPeriodName()
            + "    Fridge Lv." + fridgeLevel
            + "    Irrigation Lv." + irrigationLevel
            + "    Mowing Lv." + mowingLevel
            + "    Contracts " + GetCompanyContractCount()
            + "    Storage " + GetInventoryCount() + "/" + storageCapacity
            + "    Fertilizer: " + fertilizerStock;

        selectedPlantText.text = selectedPlantIndex >= 0
            ? "Selected seed: " + plants[selectedPlantIndex].Name + " | collected crops go to inventory, not coins."
            : "Select seed. Crops must be listed on the market to earn coins.";

        if (offlineText != null)
        {
            offlineText.text = PlayerPrefs.GetString(OfflineMessageKey, "");
        }

        for (var i = 0; i < plotButtons.Count; i++)
        {
            RefreshPlotButton(i);
        }

        for (var i = 0; i < plantButtons.Count; i++)
        {
            RefreshPlantButton(i);
        }

        for (var i = 0; i < inventoryButtons.Count; i++)
        {
            RefreshInventoryButton(i);
        }

        for (var i = 0; i < marketButtons.Count; i++)
        {
            RefreshMarketButton(i);
        }

        RefreshUpgradeButtons();

        for (var i = 0; i < workerButtons.Count; i++)
        {
            RefreshWorkerButton(i);
        }
    }

    private void RefreshPlotButton(int index)
    {
        var button = plotButtons[index];
        var label = button.GetComponentInChildren<Text>();
        var image = button.GetComponent<Image>();

        if (index >= unlockedPlotCount)
        {
            var next = index == unlockedPlotCount;
            label.text = next ? "Buy Land\n" + GetLandCost().ToString("0") : "Locked\nSide";
            image.color = next ? new Color(0.43f, 0.54f, 0.36f) : new Color(0.34f, 0.34f, 0.34f);
            button.interactable = next && coins >= GetLandCost();
            return;
        }

        button.interactable = true;
        var plot = plots[index];
        if (plot.PlantIndex < 0)
        {
            label.text = "Empty Soil\nPlant";
            image.color = new Color(0.58f, 0.43f, 0.29f);
            return;
        }

        var plant = plants[plot.PlantIndex];
        var boost = plot.Fertilized ? "\nFertilized" : "";
        if (plot.Stage == PlantStage.NeedsWater)
        {
            label.text = plant.Name + "\nWater" + boost;
            image.color = new Color(0.33f, 0.55f, 0.82f);
            return;
        }

        if (plot.Stage == PlantStage.ReadyToCut)
        {
            label.text = plant.Name + "\nCut" + boost;
            image.color = new Color(0.80f, 0.66f, 0.24f);
            return;
        }

        if (plot.Stage == PlantStage.ReadyToCollect)
        {
            label.text = plant.Name + "\nCollect" + boost;
            image.color = new Color(0.96f, 0.74f, 0.30f);
            return;
        }

        var percent = Mathf.Clamp01(plot.Growth / plant.GrowSeconds);
        label.text = plant.Name + "\nGrow " + Mathf.RoundToInt(percent * 100f) + "%" + boost;
        image.color = Color.Lerp(new Color(0.46f, 0.64f, 0.36f), new Color(0.35f, 0.78f, 0.42f), percent);
    }

    private void RefreshPlantButton(int index)
    {
        var plant = plants[index];
        var unlocked = IsPlantUnlocked(index);
        var available = unlocked && IsPlantAvailableInCurrentPeriod(plant);
        var label = plantButtons[index].GetComponentInChildren<Text>();
        var image = plantButtons[index].GetComponent<Image>();
        var remaining = Mathf.Max(0f, plant.UnlockAfterSeconds - elapsed);

        label.text = unlocked
            ? plant.Name + " | Seed " + plant.SeedCost.ToString("0") + " | " + GetPeriodText(plant) + GetOffSeasonText(plant) + " | Prime " + plant.PrimeStartSeconds.ToString("0") + "-" + plant.PrimeEndSeconds.ToString("0") + "s"
            : "Locked: " + plant.Name + " | " + remaining.ToString("0") + "s";
        image.color = available ? new Color(0.50f, 0.70f, 0.44f) : new Color(0.47f, 0.47f, 0.47f);
        plantButtons[index].interactable = unlocked;
    }

    private void RefreshInventoryButton(int index)
    {
        var plant = plants[index];
        var label = inventoryButtons[index].GetComponentInChildren<Text>();
        var shelfLife = plant.ShelfLifeSeconds * shelfLifeMultiplier;
        var freshness = plant.Inventory > 0 ? Mathf.Clamp01(1f - plant.InventoryAge / Mathf.Max(1f, shelfLife)) : 0f;
        var prime = plant.Inventory > 0 && IsPrimeAge(plant.InventoryAge, plant) ? " | PRIME" : "";
        label.text = plant.Name + " x" + plant.Inventory + " | Fresh " + Mathf.RoundToInt(freshness * 100f) + "%" + prime + " | List $" + plant.BaseMarketPrice.ToString("0");
        inventoryButtons[index].interactable = plant.Inventory > 0 && FindMarketSlotFor(index) >= 0;
    }

    private void RefreshMarketButton(int index)
    {
        var listing = marketListings[index];
        var label = marketButtons[index].GetComponentInChildren<Text>();
        var image = marketButtons[index].GetComponent<Image>();

        if (listing.PlantIndex < 0)
        {
            label.text = "Empty Shelf";
            image.color = new Color(0.50f, 0.45f, 0.36f);
            marketButtons[index].interactable = false;
            return;
        }

        var plant = plants[listing.PlantIndex];
        var shelfLife = plant.ShelfLifeSeconds * shelfLifeMultiplier;
        var freshness = Mathf.Clamp01(1f - listing.Age / Mathf.Max(1f, shelfLife));
        var prime = IsPrimeAge(listing.Age, plant) ? " PRIME" : "";
        var offSeason = GetOffSeasonSaleMultiplier(plant) > 1f ? " OFF +" + Mathf.RoundToInt((GetOffSeasonSaleMultiplier(plant) - 1f) * 100f) + "%" : "";
        label.text = plant.Name + " x" + listing.Quantity + " $" + listing.Price.ToString("0") + "\nFresh " + Mathf.RoundToInt(freshness * 100f) + "%" + prime + offSeason;
        image.color = Color.Lerp(new Color(0.42f, 0.28f, 0.20f), new Color(0.72f, 0.58f, 0.38f), freshness);
        marketButtons[index].interactable = true;
    }

    private void RefreshUpgradeButtons()
    {
        buyFertilizerButton.GetComponentInChildren<Text>().text = "Buy Fertilizer\n" + GetFertilizerBuyPrice().ToString("0");
        buyFertilizerButton.interactable = coins >= GetFertilizerBuyPrice();

        sellFertilizerButton.GetComponentInChildren<Text>().text = "Sell Fertilizer\nStock " + fertilizerStock + " | +" + GetFertilizerSellPrice().ToString("0");
        sellFertilizerButton.interactable = fertilizerStock > 0;

        buyFridgeButton.GetComponentInChildren<Text>().text = "Upgrade Fridge | slows rot x" + shelfLifeMultiplier.ToString("0.00") + "\nCost " + GetFridgeCost().ToString("0");
        buyFridgeButton.interactable = coins >= GetFridgeCost();

        buyStorageButton.GetComponentInChildren<Text>().text = "Upgrade Storage | capacity " + storageCapacity + "\nCost " + GetStorageCost().ToString("0");
        buyStorageButton.interactable = coins >= GetStorageCost();

        buyIrrigationButton.GetComponentInChildren<Text>().text = "Automate Watering | irrigation Lv." + irrigationLevel + "\nCost " + GetIrrigationCost().ToString("0");
        buyIrrigationButton.interactable = coins >= GetIrrigationCost();

        buyMowingButton.GetComponentInChildren<Text>().text = "Automate Cutting | mowing Lv." + mowingLevel + "\nCost " + GetMowingCost().ToString("0");
        buyMowingButton.interactable = coins >= GetMowingCost();

        var nextContract = GetNextCompanyContractPlant();
        if (nextContract == null)
        {
            signCompanyContractButton.GetComponentInChildren<Text>().text = "Company Contracts | no company available";
            signCompanyContractButton.interactable = false;
        }
        else
        {
            var cost = GetCompanyContractCost(nextContract);
            signCompanyContractButton.GetComponentInChildren<Text>().text = "Sign Company Contract | " + nextContract.Name + "\nNeeds Broker to sell | $" + GetCompanyContractPrice(nextContract).ToString("0") + " | Cost " + cost.ToString("0");
            signCompanyContractButton.interactable = coins >= cost;
        }
    }

    private void RefreshWorkerButton(int index)
    {
        var worker = workers[index];
        var cost = GetWorkerCost(worker);
        var label = workerButtons[index].GetComponentInChildren<Text>();
        label.text = worker.Name + " x" + GetWorkerCount(worker.Id) + " | " + worker.Note + " | Hire " + cost.ToString("0");
        workerButtons[index].interactable = coins >= cost;
    }

    private void LoadGame()
    {
        if (!PlayerPrefs.HasKey(SaveKey))
        {
            return;
        }

        var data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
        if (data == null)
        {
            return;
        }

        coins = Mathf.Max(0f, data.Coins);
        elapsed = Mathf.Max(0f, data.Elapsed);
        selectedPlantIndex = data.SelectedPlantIndex >= 0 && data.SelectedPlantIndex < plants.Count ? data.SelectedPlantIndex : -1;
        unlockedPlotCount = Mathf.Clamp(data.UnlockedPlotCount <= 0 ? StartingPlotCount : data.UnlockedPlotCount, StartingPlotCount, MaxPlotCount);
        fertilizerStock = Mathf.Max(0, data.FertilizerStock);
        fertilizerMarketStock = Mathf.Max(0, data.FertilizerMarketStock);
        fridgeLevel = Mathf.Max(0, data.FridgeLevel);
        storageLevel = Mathf.Max(0, data.StorageLevel);
        irrigationLevel = Mathf.Max(0, data.IrrigationLevel);
        mowingLevel = Mathf.Max(0, data.MowingLevel);

        for (var i = 0; i < plots.Length && data.Plots != null && i < data.Plots.Length; i++)
        {
            var savedPlant = data.Plots[i].PlantIndex;
            plots[i].PlantIndex = savedPlant >= 0 && savedPlant < plants.Count ? savedPlant : -1;
            plots[i].Growth = Mathf.Max(0f, data.Plots[i].Growth);
            plots[i].TimeUntilWater = Mathf.Max(0f, data.Plots[i].TimeUntilWater);
            plots[i].Fertilized = data.Plots[i].Fertilized;
            plots[i].Stage = plots[i].PlantIndex >= 0 ? (PlantStage)Mathf.Clamp(data.Plots[i].Stage, 1, 4) : PlantStage.Empty;
        }

        if (data.PlantInventory != null)
        {
            for (var i = 0; i < plants.Count && i < data.PlantInventory.Length; i++)
            {
                plants[i].Inventory = Mathf.Max(0, data.PlantInventory[i]);
            }
        }

        if (data.PlantInventoryAge != null)
        {
            for (var i = 0; i < plants.Count && i < data.PlantInventoryAge.Length; i++)
            {
                plants[i].InventoryAge = Mathf.Max(0f, data.PlantInventoryAge[i]);
            }
        }

        if (data.CompanyContracts != null)
        {
            for (var i = 0; i < plants.Count && i < data.CompanyContracts.Length; i++)
            {
                plants[i].CompanyContractActive = data.CompanyContracts[i];
            }
        }

        if (data.MarketListings != null)
        {
            for (var i = 0; i < marketListings.Length && i < data.MarketListings.Length; i++)
            {
                var saved = data.MarketListings[i];
                var plantIndex = saved.PlantIndex >= 0 && saved.PlantIndex < plants.Count ? saved.PlantIndex : -1;
                marketListings[i].PlantIndex = plantIndex;
                marketListings[i].Quantity = plantIndex >= 0 ? Mathf.Max(0, saved.Quantity) : 0;
                marketListings[i].Price = Mathf.Max(1f, saved.Price);
                marketListings[i].Age = Mathf.Max(0f, saved.Age);
                marketListings[i].SellTimer = Mathf.Max(0f, saved.SellTimer);
                if (marketListings[i].Quantity <= 0)
                {
                    marketListings[i].Clear();
                }
            }
        }

        ApplyCounts(data.WorkerIds, data.WorkerCounts, workerCounts);
        ApplyOfflineProgress(data.LastUtcTicks);
    }

    private void ApplyOfflineProgress(long lastUtcTicks)
    {
        if (lastUtcTicks <= 0)
        {
            return;
        }

        var secondsAway = Mathf.Clamp((float)(DateTime.UtcNow - new DateTime(lastUtcTicks, DateTimeKind.Utc)).TotalSeconds, 0f, 8f * 60f * 60f);
        if (secondsAway < 15f)
        {
            return;
        }

        var coinsBefore = coins;
        TickGame(secondsAway, true);
        var minutes = Mathf.FloorToInt(secondsAway / 60f);
        var effectiveMinutes = Mathf.FloorToInt(secondsAway * OfflineEfficiency / 60f);
        var earned = Mathf.FloorToInt(coins - coinsBefore);
        var message = "Offline: " + minutes + "m away counted as " + effectiveMinutes + "m. Shelves can still rot.";
        if (earned > 0)
        {
            message += " +" + earned + " coins";
        }

        PlayerPrefs.SetString(OfflineMessageKey, message);
    }

    private void SaveGame()
    {
        var data = new SaveData();
        data.Coins = coins;
        data.Elapsed = elapsed;
        data.SelectedPlantIndex = selectedPlantIndex;
        data.UnlockedPlotCount = unlockedPlotCount;
        data.FertilizerStock = fertilizerStock;
        data.FertilizerMarketStock = fertilizerMarketStock;
        data.FridgeLevel = fridgeLevel;
        data.StorageLevel = storageLevel;
        data.IrrigationLevel = irrigationLevel;
        data.MowingLevel = mowingLevel;
        data.LastUtcTicks = DateTime.UtcNow.Ticks;
        data.Plots = new PlotSave[plots.Length];
        data.PlantInventory = new int[plants.Count];
        data.PlantInventoryAge = new float[plants.Count];
        data.CompanyContracts = new bool[plants.Count];
        data.MarketListings = new MarketSave[marketListings.Length];

        for (var i = 0; i < plots.Length; i++)
        {
            data.Plots[i] = new PlotSave
            {
                PlantIndex = plots[i].PlantIndex,
                Growth = plots[i].Growth,
                TimeUntilWater = plots[i].TimeUntilWater,
                Fertilized = plots[i].Fertilized,
                Stage = (int)plots[i].Stage
            };
        }

        for (var i = 0; i < plants.Count; i++)
        {
            data.PlantInventory[i] = plants[i].Inventory;
            data.PlantInventoryAge[i] = plants[i].InventoryAge;
            data.CompanyContracts[i] = plants[i].CompanyContractActive;
        }

        for (var i = 0; i < marketListings.Length; i++)
        {
            data.MarketListings[i] = new MarketSave
            {
                PlantIndex = marketListings[i].PlantIndex,
                Quantity = marketListings[i].Quantity,
                Price = marketListings[i].Price,
                Age = marketListings[i].Age,
                SellTimer = marketListings[i].SellTimer
            };
        }

        FillCounts(workerCounts, out data.WorkerIds, out data.WorkerCounts);

        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private void ApplyCounts(string[] ids, int[] counts, Dictionary<string, int> target)
    {
        if (ids == null || counts == null)
        {
            return;
        }

        for (var i = 0; i < ids.Length && i < counts.Length; i++)
        {
            if (target.ContainsKey(ids[i]))
            {
                target[ids[i]] = Mathf.Max(0, counts[i]);
            }
        }
    }

    private void FillCounts(Dictionary<string, int> source, out string[] ids, out int[] counts)
    {
        ids = new string[source.Count];
        counts = new int[source.Count];
        var index = 0;
        foreach (var pair in source)
        {
            ids[index] = pair.Key;
            counts[index] = pair.Value;
            index++;
        }
    }

    private static void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null)
        {
            return;
        }

        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    private static GameObject CreatePanel(Transform parent, string name, Color color)
    {
        var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);
        panel.GetComponent<Image>().color = color;
        return panel;
    }

    private static GameObject CreateGrid(Transform parent, string name, int columns, Vector2 spacing, Vector2 cellSize)
    {
        var grid = new GameObject(name, typeof(RectTransform), typeof(GridLayoutGroup));
        grid.transform.SetParent(parent, false);
        var layout = grid.GetComponent<GridLayoutGroup>();
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = columns;
        layout.spacing = spacing;
        layout.cellSize = cellSize;
        return grid;
    }

    private static Button CreateButton(Transform parent, string text, Color color)
    {
        var buttonObject = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        buttonObject.GetComponent<Image>().color = color;
        var button = buttonObject.GetComponent<Button>();

        var label = CreateText(buttonObject.transform, text, 18, FontStyle.Bold, Color.white);
        label.alignment = TextAnchor.MiddleCenter;
        Stretch(label.rectTransform);
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 9;
        label.resizeTextMaxSize = 18;
        return button;
    }

    private static Text CreateText(Transform parent, string value, int size, FontStyle style, Color color)
    {
        var textObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(parent, false);
        var text = textObject.GetComponent<Text>();
        text.text = value;
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetRect(RectTransform rect, Vector2 min, Vector2 max, Vector2 anchorMin, Vector2 anchorMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }

    private enum PlantStage
    {
        Empty = 0,
        Growing = 1,
        NeedsWater = 2,
        ReadyToCut = 3,
        ReadyToCollect = 4
    }

    [Serializable]
    private sealed class PlantDef
    {
        public PlantDef(string name, string note, float unlockAfterSeconds, float seedCost, float growSeconds, float yield, float waterIntervalSeconds, float shelfLifeSeconds, float primeStartSeconds, float primeEndSeconds, float priceSensitivity, int periodMask, bool hasOffSeasonPremium, float offSeasonPriceMultiplier, bool companyContractAvailable)
        {
            Name = name;
            Note = note;
            UnlockAfterSeconds = unlockAfterSeconds;
            SeedCost = seedCost;
            GrowSeconds = growSeconds;
            Yield = yield;
            WaterIntervalSeconds = waterIntervalSeconds;
            ShelfLifeSeconds = shelfLifeSeconds;
            PrimeStartSeconds = primeStartSeconds;
            PrimeEndSeconds = primeEndSeconds;
            PriceSensitivity = priceSensitivity;
            PeriodMask = periodMask;
            HasOffSeasonPremium = hasOffSeasonPremium;
            OffSeasonPriceMultiplier = offSeasonPriceMultiplier;
            CompanyContractAvailable = companyContractAvailable;
            BaseMarketPrice = Mathf.Ceil(yield * 1.25f);
        }

        public string Name { get; private set; }
        public string Note { get; private set; }
        public float UnlockAfterSeconds { get; private set; }
        public float SeedCost { get; private set; }
        public float GrowSeconds { get; private set; }
        public float Yield { get; private set; }
        public float WaterIntervalSeconds { get; private set; }
        public float ShelfLifeSeconds { get; private set; }
        public float PrimeStartSeconds { get; private set; }
        public float PrimeEndSeconds { get; private set; }
        public float PriceSensitivity { get; private set; }
        public int PeriodMask { get; private set; }
        public bool HasOffSeasonPremium { get; private set; }
        public float OffSeasonPriceMultiplier { get; private set; }
        public bool CompanyContractAvailable { get; private set; }
        public float BaseMarketPrice { get; private set; }
        public int Inventory;
        public float InventoryAge;
        public bool CompanyContractActive;
    }

    [Serializable]
    private sealed class WorkerDef
    {
        public WorkerDef(string id, string name, string note, float baseCost, float costMultiplier, float actionIntervalSeconds)
        {
            Id = id;
            Name = name;
            Note = note;
            BaseCost = baseCost;
            CostMultiplier = costMultiplier;
            ActionIntervalSeconds = actionIntervalSeconds <= 0f ? 999f : actionIntervalSeconds;
        }

        public string Id { get; private set; }
        public string Name { get; private set; }
        public string Note { get; private set; }
        public float BaseCost { get; private set; }
        public float CostMultiplier { get; private set; }
        public float ActionIntervalSeconds { get; private set; }
    }

    [Serializable]
    private sealed class PlotState
    {
        public int PlantIndex = -1;
        public float Growth;
        public float TimeUntilWater;
        public bool Fertilized;
        public PlantStage Stage = PlantStage.Empty;
    }

    [Serializable]
    private sealed class MarketListing
    {
        public int PlantIndex = -1;
        public int Quantity;
        public float Price;
        public float Age;
        public float SellTimer;

        public void Clear()
        {
            PlantIndex = -1;
            Quantity = 0;
            Price = 0f;
            Age = 0f;
            SellTimer = 0f;
        }
    }

    [Serializable]
    private sealed class SaveData
    {
        public float Coins;
        public float Elapsed;
        public int SelectedPlantIndex;
        public int UnlockedPlotCount;
        public int FertilizerStock;
        public int FertilizerMarketStock;
        public int FridgeLevel;
        public int StorageLevel;
        public int IrrigationLevel;
        public int MowingLevel;
        public long LastUtcTicks;
        public PlotSave[] Plots;
        public int[] PlantInventory;
        public float[] PlantInventoryAge;
        public bool[] CompanyContracts;
        public MarketSave[] MarketListings;
        public string[] WorkerIds;
        public int[] WorkerCounts;
    }

    [Serializable]
    private sealed class PlotSave
    {
        public int PlantIndex;
        public float Growth;
        public float TimeUntilWater;
        public bool Fertilized;
        public int Stage;
    }

    [Serializable]
    private sealed class MarketSave
    {
        public int PlantIndex;
        public int Quantity;
        public float Price;
        public float Age;
        public float SellTimer;
    }
}
