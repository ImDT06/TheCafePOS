using TheCafePOS_WPF.Models;
namespace TheCafePOS_WPF.Services;
public partial class DataStoreService
{
    public DraftOrder? Draft { get; private set; }
    public void SaveDraft(DraftOrder? draft) => Mutate(() => Draft = draft);
    public void SaveWorkspace(IEnumerable<HeldOrderInfo> held, DraftOrder? draft)
    {
        var before = Draft;
        try { Draft = draft; _db.WritePair("store", Snapshot(), "held-orders", held.ToList()); }
        catch { Draft = before; throw; }
    }
    private static readonly string[] FinishedService = { "Đã giao", "Dừng phục vụ", "Legacy" };
    private static bool StillMaking(Order o) => o.Items.Any(i => i.ReadyQuantity < i.Quantity);

    /// <summary>Orders of the day still to make or hand over, first paid first (order number breaks ties).</summary>
    public List<Order> BarQueue(DateTime day) => CompletedOrders
        .Where(o => !o.IsCancelled && !FinishedService.Contains(o.FulfillmentStatus) && o.CreatedAt.Date == day.Date)
        .OrderBy(o => o.CreatedAt).ThenBy(o => o.DailyOrderNumber).ToList();

    /// <summary>The oldest order with drinks not made yet: what the bar should start on.</summary>
    public Order? NextToMake(DateTime day) => BarQueue(day).FirstOrDefault(StillMaking);

    /// <summary>An older order of the same day still being made, so the bar can be reminded; null when this one is next.</summary>
    public Order? OlderStillMaking(string orderId)
    {
        var order = CompletedOrders.Single(o => o.Id == orderId);
        return BarQueue(order.CreatedAt).TakeWhile(o => o.Id != orderId).FirstOrDefault(StillMaking);
    }

    public void UpdateFulfillment(string orderId, string action, string? lineId = null, string reason = "")
    {
        _auth.RequireSignedIn();
        var order = CompletedOrders.Single(o => o.Id == orderId);
        if (order.FulfillmentStatus == "Legacy") throw new InvalidOperationException("Đơn lịch sử không theo dõi phục vụ.");
        // A cancelled order also ends as "Dừng phục vụ"; it was refunded in full, so it must not be reopened.
        if (order.IsCancelled) throw new InvalidOperationException("Đơn đã hủy, không cập nhật tiến độ được.");
        if (action is "reopen" or "stop")
        {
            _auth.RequireManager();
            if (string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Cần nhập lý do.");
        }
        else if (order.FulfillmentStatus is "Đã giao" or "Dừng phục vụ") throw new InvalidOperationException("Đơn đã kết thúc; cần chủ quán mở lại.");
        var line = lineId == null ? null : order.Items.Single(i => i.Id == lineId);
        string Describe() => order.FulfillmentStatus + " | " + string.Join(";", order.Items.Select(i => $"{i.Id}:{i.ReadyQuantity}/{i.DeliveredQuantity}"));
        var before = Describe();
        Mutate(() =>
        {
            switch (action)
            {
                case "start": order.FulfillmentStatus = "Đang làm"; break;
                case "ready" when line != null && line.ReadyQuantity < line.Quantity: line.ReadyQuantity++; break;
                case "deliver" when line != null && line.DeliveredQuantity < line.ReadyQuantity: line.DeliveredQuantity++; break;
                case "undo" when line != null && line.ReadyQuantity > line.DeliveredQuantity: line.ReadyQuantity--; break;
                case "all-ready": foreach (var item in order.Items) item.ReadyQuantity = item.Quantity; break;
                case "all-delivered" when order.Items.All(i => i.ReadyQuantity == i.Quantity): foreach (var item in order.Items) item.DeliveredQuantity = item.Quantity; break;
                case "stop": order.FulfillmentStatus = "Dừng phục vụ"; break;
                case "reopen":
                    if (order.FulfillmentStatus is not ("Đã giao" or "Dừng phục vụ")) throw new InvalidOperationException("Chỉ mở lại đơn đã kết thúc.");
                    foreach (var item in order.Items) item.DeliveredQuantity = 0;
                    order.FulfillmentStatus = "Đang làm"; break;
                default: throw new InvalidOperationException("Thao tác không hợp lệ hoặc chưa làm đủ món.");
            }
            if (action != "stop") order.FulfillmentStatus = order.Items.All(i => i.DeliveredQuantity == i.Quantity) ? "Đã giao"
                : order.Items.All(i => i.ReadyQuantity == i.Quantity) ? "Chờ giao" : "Đang làm";
            order.ServiceEvents.Add(new() { Operator = _auth.CurrentUser!.Username, Action = action, Before = before, After = Describe(), Reason = reason.Trim() });
        });
    }
}
