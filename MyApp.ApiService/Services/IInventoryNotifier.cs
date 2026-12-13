namespace CampusPret.ApiService.Services;

public interface IInventoryNotifier
{
    Task NotifyChangedAsync(CancellationToken ct);
}
