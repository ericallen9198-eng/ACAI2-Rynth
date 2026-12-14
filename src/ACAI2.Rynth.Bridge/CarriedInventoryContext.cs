using ACAI2.Protocol;
using ACAI2.Rynth.Core.Keyfer;
namespace ACAI2.Bridge;

internal static class CarriedInventoryContext
{
    internal static object For(KeyferAsk ask,DateTime now)
    {
        var x=ask.InventoryObservation;
        bool ValidOrigin(CarriedEvidence e)=>e.Origin==null?!e.EntireStackSourceKnown:
            CarriedInventoryLedger.ValidOrigin(e.Origin)&&e.Origin.Id==e.Item.Id&&e.Origin.Template==e.Item.Template&&e.Origin.Name==e.Item.Name&&
            e.Origin.Created==e.Item.Created&&(e.Item.Created>0||e.Origin.Session==ask.InstanceId)&&e.Origin.AcquiredUtc<=now.AddSeconds(5)&&
            (!e.EntireStackSourceKnown||e.Item.QuantityKnown&&e.Item.Stackable==false&&e.Item.Count==1&&e.Origin.ObservedQuantity==1);
        bool valid=x!=null&&ask.Channel!="Discord"&&string.Equals(x.Server,ask.Server,StringComparison.OrdinalIgnoreCase)&&string.Equals(x.Character,ask.Character,StringComparison.OrdinalIgnoreCase)&&
            x.InstanceId==ask.InstanceId&&x.Available&&x.CapturedUtc<=now.AddSeconds(5)&&now-x.CapturedUtc<=TimeSpan.FromSeconds(15)&&
            x.TotalItems is >=0 and <=2048&&x.Items is {Length:<=24}&&x.Items.Length<=x.TotalItems&&x.IsExcerpt==(x.TotalItems>x.Items.Length)&&x.Items.Select(e=>e?.Item?.Id).Distinct().Count()==x.Items.Length&&
            (x.FocusName==null?x.FocusMatches==null:CarriedInventoryLedger.Text(x.FocusName,160)&&x.FocusMatches is >=0 and <=2048&&
                x.FocusMatches>=x.Items.Count(e=>e?.Item?.Name?.Equals(x.FocusName,StringComparison.OrdinalIgnoreCase)==true))&&
            x.Status is {Length:<=1000}&&!x.Status.Any(char.IsControl)&&x.Items.All(e=>e!=null&&CarriedInventoryLedger.Valid(e.Item)&&ValidOrigin(e));
        return valid?x!:new{status="Current carried inventory unavailable, stale, or from a different client. Historical chest memories do not prove current ownership."};
    }
}
