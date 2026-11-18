using System.Reflection;

namespace MechSoft.Infrastructure.Tests.Support;

/// <summary>
/// Builds PartSaveDto and reads result objects by member name. The repository snapshot used to write these tests
/// does not show the record declarations, so the constructor is matched by parameter name (case-insensitive) instead of
/// by position. If you prefer plain "new PartSaveDto(...)" calls, replace Save() with one.
/// </summary>
public static class Dtos
{
    public static PartSaveDto Save(
        string sku = "TST-001", string name = "Test Part", string material = "Steel", string category = "Test",
        string? notes = null, IEnumerable<(string Label, string Value)>? specs = null,
        string vendorName = "", string contact = "", string email = "", string phone = "")
    {
        var specList = (specs ?? Array.Empty<(string, string)>())
            .Select((s, i) => new PartSpecDto(s.Label, s.Value, i)).ToList();

        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Sku"] = sku, ["Name"] = name, ["Material"] = material, ["Category"] = category, ["Notes"] = notes,
            ["Specs"] = specList, ["VendorName"] = vendorName, ["VendorContactPerson"] = contact,
            ["VendorEmail"] = email, ["VendorPhone"] = phone,
        };

        var ctor = typeof(PartSaveDto).GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
        var parameters = ctor.GetParameters();
        if (parameters.Length == 0)
        {
            var instance = Activator.CreateInstance(typeof(PartSaveDto))!;
            foreach (var prop in typeof(PartSaveDto).GetProperties().Where(p => p.CanWrite))
                if (values.TryGetValue(prop.Name, out var v)) prop.SetValue(instance, Coerce(v, prop.PropertyType));
            return (PartSaveDto)instance;
        }

        var args = parameters.Select(p =>
        {
            if (values.TryGetValue(p.Name!, out var v)) return Coerce(v, p.ParameterType);
            return p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null;
        }).ToArray();
        return (PartSaveDto)ctor.Invoke(args);
    }

    private static object? Coerce(object? value, Type target) =>
        value is List<PartSpecDto> list && target.IsArray ? list.ToArray() : value;

    /// <summary>Name of the outcome enum value of PartSaveResult or StockUpdateResult (Success, Conflict, NotFound, ...).</summary>
    public static string Outcome(object result) =>
        result.GetType().GetProperties().First(p => p.PropertyType.IsEnum).GetValue(result)!.ToString()!;

    /// <summary>The part id carried by a successful PartSaveResult (its only string member).</summary>
    public static string? CreatedId(object result) =>
        result.GetType().GetProperties().Where(p => p.PropertyType == typeof(string))
            .Select(p => p.GetValue(result) as string).FirstOrDefault(s => s is not null);

    public static byte[]? PhotoBytes(object photo) =>
        photo.GetType().GetProperties().First(p => p.PropertyType == typeof(byte[])).GetValue(photo) as byte[];

    public static string? PhotoContentType(object photo) =>
        photo.GetType().GetProperties().First(p => p.PropertyType == typeof(string)).GetValue(photo) as string;
}
