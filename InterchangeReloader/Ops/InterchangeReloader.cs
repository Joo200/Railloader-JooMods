using System.Collections.Generic;
using System.Linq;
using Game;
using Game.State;
using Model;
using Model.Definition.Data;
using Model.Ops;
using Model.Ops.Definition;
using Serilog;
using UI.Builder;
using UnityEngine;
using ILogger = Serilog.ILogger;
using Random = UnityEngine.Random;

namespace InterchangeReloader.Ops;

public class InterchangeReloader : IndustryComponent
{
    private static ILogger logger = Log.ForContext<InterchangeReloader>();

    public static readonly List<InterchangeReloader> Reloaders = new();
    
    public float MinCarTime { get; private set; } = 2.0f;
    public float MaxCarTime { get; private set; } = 6.0f;

    public int MaxCars { get; private set; } = 12;

    public List<Load> ExampleLoads { get; private set; } = new();

    public static bool SkomActive = false;

    public override bool AcceptsCarsWithLoad(Load load)
    {
        return !Disabled && IsProgressionEnabled && Industry.IsProgressionEnabled;
    }

    public bool Disabled
    {
        get => Industry.Storage.InterchangeDisabled;
        set => Industry.Storage.SetInterchangeDisabled(value);
    }

    public InterchangeReloader()
    {
        Reloaders.Add(this);
    }

    public void Populate(InterchangeReloaderDTO dto)
    {
        MinCarTime = dto.minCarTime;
        MaxCarTime = dto.maxCarTime;
        MaxCars = dto.maxCars;
        ExampleLoads = dto.loads?.Select(CarLoadLibrary.GetLoad).Where(l => l != null).ToList()! ?? new List<Load>();
    }

    protected override void OnCompleteWaybill(IIndustryContext ctx, IOpsCar car, Waybill waybill)
    {
        base.OnCompleteWaybill(ctx, car, waybill);
        float contractMultiplier = Industry.Contract.HasValue && Industry.Contract.Value.Percent > 0 ? Industry.Contract.Value.Percent : 1.0f;
        float multiplier = contractMultiplier != 0 ? 1 / contractMultiplier : 1.0f;
        var yeetTime = ctx.Now.AddingHours(Random.Range(MinCarTime * multiplier, MaxCarTime * multiplier));
        ctx.SetDateTime("yeet-" + car.Id, yeetTime);
    }

    private struct Order
    {
        public Load? Load;
        public IndustryComponent Destination;
        public bool NoPayment;
        public string? Tag;
    }

    private static bool IsValidTarget(IndustryComponent component, out Load? load, out bool orderEmpties, out bool orderLoads, out float maxStorage)
    {
        load = null;
        orderEmpties = false;
        orderLoads = false;
        maxStorage = 0f;
        switch (component)
        {
            case IndustryLoader industryLoader:
                load = industryLoader.load;
                orderEmpties = industryLoader.orderEmpties;
                maxStorage = industryLoader.maxStorage;
                return true;
            case IndustryUnloader industryUnloader:
                load = industryUnloader.load;
                orderLoads = industryUnloader.orderLoads;
                maxStorage = industryUnloader.maxStorage;
                return true;
            case TeleportLoadingIndustry teleportLoadingIndustry:
                load = teleportLoadingIndustry.load;
                orderEmpties = teleportLoadingIndustry.orderEmpties;
                maxStorage = teleportLoadingIndustry.maxStorage;
                return true;
            default:
                return false;
        }
    }

    private Order? FindOrderForCar(IOpsCar car)
    {
        var candidates = new List<Order>();
        var now = TimeWeather.Now;

        foreach (var industry in OpsController.Shared.AllIndustries)
        {
            if (!industry.IsProgressionEnabled || !industry.HasActiveContract(now))
                continue;

            foreach (var (component, context) in industry.EnumerateComponentContexts(0.0f))
            {
                if (!component.IsProgressionEnabled || !component.carTypeFilter.Matches(car.CarType))
                    continue;

                if (!IsValidTarget(component, out var load, out var orderEmpties, out var orderLoads, out var maxStorage))
                    continue;

                if (orderEmpties || orderLoads)
                {
                    float inStorage = context.QuantityInStorage(load);
                    float onOrder = context.QuantityOnOrder(load) + context.AvailableCapacityInCars(load);

                    if (inStorage + onOrder < maxStorage)
                    {
                        candidates.Add(new Order
                        {
                            Load = orderLoads ? load : null,
                            Destination = component,
                            NoPayment = false,
                            Tag = null
                        });
                    }
                }
            }
        }

        if (candidates.Count == 0) return null;
        return candidates[Random.Range(0, candidates.Count)];
    }

    public override void Service(IIndustryContext ctx)
    {
        int interchangeCars = 0;
        int reorderedCars = 0;
        foreach (IOpsCar car in CarsAtPosition())
        {
            var yeetTime = ctx.GetDateTime("yeet-" + car.Id, car.Waybill.HasValue ? car.Waybill.Value.Created.AddingHours(MinCarTime) : ctx.Now);
            if (yeetTime > ctx.Now || !car.Waybill.HasValue)
                continue;
            
            ctx.CounterClear("yeet-" + car.Id);
            
            var order = FindOrderForCar(car);
            if (order.HasValue)
            {
                GenerateWaybillForCar(car, ctx, order.Value);
                reorderedCars++;
            }
            else
            {
                int rd = Random.Range(0, ExampleLoads.Count + 1);
                if (ExampleLoads.Count == 0 || rd == ExampleLoads.Count)
                {
                    ctx.OrderAwayEmpty(car, null, false);
                }
                else
                {
                    ReflectionUtils.RestockCar(car, ExampleLoads[rd]);
                    ctx.OrderAwayLoaded(car, null, false);
                }
                    
                interchangeCars++;
            }
        }
    }

    public override void OrderCars(IIndustryContext ctx)
    {
        int cars = ctx.NumberOfCarsOnOrderForTag(null);
        int maxExpected = Mathf.RoundToInt(MaxCars * (SkomActive ? 0.5f : 1.0f));
        int order = maxExpected - cars;
        logger.Information($"Ordered {order} cars for {DisplayName}.");
        if (order <= 0) return;
        for (int i = 0; i < order; i++)
        {
            int rd = Random.Range(0, ExampleLoads.Count + 1);
            if (ExampleLoads.Count == 0 || rd == ExampleLoads.Count)
                ctx.OrderEmpty(carTypeFilter, null, OrderQuantity.CarCount(1), null, false);
            else
                ctx.OrderLoad(carTypeFilter, ExampleLoads[rd], OrderQuantity.CarCount(1), null, false);
        }
    }

    private IEnumerable<IOpsCar> CarsAtPosition()
    {
        foreach (Car car in OpsController.Shared.CarsAtPosition(this))
        {
            float num = 0.05f;
            if (Mathf.Abs(car.velocity) <= num)
            {
                var adapter = new OpsCarAdapter(car, OpsController.Shared);

                if (!adapter.Waybill.HasValue || adapter.IsOwnedByPlayer)
                {
                    continue;
                }

                if (!adapter.Waybill.Value.Destination.Equals(this))
                {
                    continue;
                }

                yield return adapter;
            }
        }
    }

    private void GenerateWaybillForCar(IOpsCar car, IIndustryContext ctx, Order order)
    {
        var controller = OpsController.Shared;
        var tons = ReflectionUtils.RestockCar(car, order.Load);
        int payment = 0;
        if (!order.NoPayment)
        {
            controller.TryPaymentForMove(this, order.Destination, (int)tons, out payment);
        }
        int graceDays = controller.CalculateGraceDays(this, order.Destination);
        Waybill waybill = new Waybill(ctx.Now, new OpsCarPosition?(this), order.Destination, payment, false, order.Tag, graceDays);
        TrainController.Shared.CarForId(car.Id).SetWaybill(new Waybill?(waybill));
        StateManager.Shared.OpsHistory.RecordWaybillCreated(car.Id, waybill, GetIndustryIdForPosition(controller, waybill.Origin), GetIndustryIdForPosition(controller, new OpsCarPosition?(waybill.Destination)));
        logger.Information($"Changing the waybill of {car.DisplayName} to target {order.Destination.DisplayName}.");
    }

    private static string? GetIndustryIdForPosition(OpsController controller, OpsCarPosition? position)
    {
        if (!position.HasValue) return null;
        return controller.AllIndustryComponents.FirstOrDefault(ic => ic.Identifier == position.Value.Identifier)?.Industry?.identifier;
    }

    public override void BuildPanel(UIPanelBuilder builder)
    {
    }
}
