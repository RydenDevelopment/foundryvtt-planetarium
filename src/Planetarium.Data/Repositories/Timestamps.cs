namespace Planetarium.Data.Repositories;

/// <summary>
/// Conventions shared by both query modes:
/// <list type="bullet">
/// <item><c>CreatedUtc</c> is set once, on insert (to now, if the caller left it empty), and never updated.</item>
/// <item><c>UpdatedUtc</c> is set to now on every insert and update.</item>
/// </list>
/// </summary>
internal static class Timestamps
{
    public const string Created = "CreatedUtc";

    public const string Updated = "UpdatedUtc";

    public static void OnAdd(object entity)
    {
        var created = entity.GetType().GetProperty(Created);
        if (created?.PropertyType == typeof(DateTime) && (DateTime)created.GetValue(entity)! == default)
        {
            created.SetValue(entity, DateTime.UtcNow);
        }

        OnUpdate(entity);
    }

    public static void OnUpdate(object entity)
    {
        var updated = entity.GetType().GetProperty(Updated);
        if (updated?.PropertyType == typeof(DateTime))
        {
            updated.SetValue(entity, DateTime.UtcNow);
        }
    }
}
