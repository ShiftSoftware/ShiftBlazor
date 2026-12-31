using ShiftSoftware.ShiftEntity.Model;
using ShiftSoftware.ShiftEntity.Model.Dtos;

namespace ShiftBlazor.Tests.Shared.DTOs
{
    /// <summary>
    /// A user as the autocomplete reads it from the test API (/api/Users): only the ID and the name.
    /// ShiftAutocomplete needs the [ShiftEntityKeyAndName] attribute to know which fields are the value and the text.
    /// </summary>
    [ShiftEntityKeyAndName(nameof(ID), nameof(Name))]
    public class UserSelectItem : ShiftEntityListDTO
    {
        public override string? ID { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
