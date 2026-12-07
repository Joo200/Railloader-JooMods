using System.Collections.Generic;
using System.Linq;
using Game;
using Game.State;
using HarmonyLib;
using Helpers;
using Model;
using Model.Ops;
using Model.Ops.Definition;

namespace NotEnoughMadness.Patches;

[HarmonyPatch(typeof(OpsController), "WaybillCarToInterchange")]
public static class OpsController_WaybillCarToInterchange_Patch
{
    public static bool IsCatchingOrders { get; private set; }
    public static readonly List<CaughtOrder> CaughtOrders = new();

    public struct CaughtOrder
    {
        public OrderCriteria Criteria;
        public OrderQuantity Quantity;
        public OpsCarPosition Position;
        public string OrderTag;
        public bool NoPayment;
    }

    public static bool Prefix(OpsController __instance, IOpsCar car, OpsCarPosition carPosition, string orderTag, bool noPayment)
    {
        
        
        CaptureOrders(__instance);

        var modelCar = TrainController.Shared.CarForId(car.Id);
        for (int i = 0; i < CaughtOrders.Count; i++)
        {
            var order = CaughtOrders[i];
            if (Matches(modelCar, car, order.Criteria))
            {
                OpsCarPosition destination = order.Position;
                int payment = 0;
                if (!order.NoPayment && !__instance.TryPaymentForMove(carPosition, destination, car.WeightInTons, out payment))
                {
                    continue;
                }
                int graceDays = __instance.CalculateGraceDays(carPosition, destination);
                Waybill waybill = new Waybill(TimeWeather.Now, new OpsCarPosition?(carPosition), destination, payment, false, order.OrderTag, graceDays);
                modelCar.SetWaybill(new Waybill?(waybill));
                StateManager.Shared.OpsHistory.RecordWaybillCreated(car.Id, waybill, GetIndustryIdForPosition(__instance, waybill.Origin), GetIndustryIdForPosition(__instance, new OpsCarPosition?(waybill.Destination)));
                
                CaughtOrders.RemoveAt(i);
                return false;
            }
        }

        return true;
    }

    public static void CaptureOrders(OpsController controller)
    {
        CaughtOrders.Clear();
        IsCatchingOrders = true;
        try
        {
            controller.RequestIndustriesOrderCars();
        }
        finally
        {
            IsCatchingOrders = false;
        }
        CaughtOrders.Shuffle(controller.Random);
    }

    private static string? GetIndustryIdForPosition(OpsController controller, OpsCarPosition? position)
    {
        if (!position.HasValue) return null;
        return controller.AllIndustryComponents.FirstOrDefault(ic => ic.Identifier == position.Value.Identifier)?.Industry?.identifier;
    }

    private static bool Matches(Car modelCar, IOpsCar car, OrderCriteria criteria)
    {
        if (criteria.CarTypeFilter != null && !criteria.CarTypeFilter.Matches(car.CarType))
            return false;

        if (criteria.IsEmpty)
        {
            return modelCar.IsLoadEmpty();
        }
        else
        {
            return criteria.Load != null && !modelCar.IsLoadEmpty() && car.QuantityOfLoad(criteria.Load).quantity > 0;
        }
    }
}

[HarmonyPatch(typeof(OpsController), nameof(OpsController.AddOrderForInboundCar))]
public static class OpsController_AddOrderForInboundCar_Patch
{
    public static bool Prefix(OpsController __instance, OrderCriteria criteria, OrderQuantity quantity, OpsCarPosition position, string orderTag, bool noPayment, ref bool __result)
    {
        if (OpsController_WaybillCarToInterchange_Patch.IsCatchingOrders)
        {
            OpsController_WaybillCarToInterchange_Patch.CaughtOrders.Add(new OpsController_WaybillCarToInterchange_Patch.CaughtOrder
            {
                Criteria = criteria,
                Quantity = quantity,
                Position = position,
                OrderTag = orderTag,
                NoPayment = noPayment
            });
            __result = true;
            return false;
        }
        return true;
    }
}
