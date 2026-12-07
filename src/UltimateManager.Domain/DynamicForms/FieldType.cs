namespace UltimateManager.Domain.DynamicForms;

/// <summary>
/// Identifies the semantic type of a user-defined field.
/// This enum is part of the domain contract and must remain stable for persisted values.
/// </summary>
public enum FieldType
{
    ShortText,
    LongText,
    Number,
    Date,
    Phone,
    Address,
    GeoPoint,
    Email,
    Url,
    Checkbox,
    Dropdown,
    Comment,
    Document,
    Meetings
}
