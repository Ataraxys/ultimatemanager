namespace UltimateManager.Domain.Enums;

/// <summary>
/// Business-level type of a user-defined field.
/// Numeric ordering is persisted by the current SQLite schema; preserve existing values.
/// </summary>
public enum FieldType
{
    ShortText = 0,
    LongText = 1,
    Number = 2,
    Date = 3,
    Phone = 4,
    Address = 5,
    GeoPoint = 6,
    Email = 7,
    Url = 8,
    Checkbox = 9,
    Dropdown = 10,
    Comment = 11,
    Document = 12,
    Meetings = 13,
    AgendaHistory = 14
}
