using ShiftSoftware.ShiftEntity.Model.Dtos;
using System.ComponentModel.DataAnnotations;

namespace ShiftBlazor.Tests.Shared.DTOs
{
    /// <summary>The record behind the viewer's "/form-fixes" page. The test API can read, save and delete it.</summary>
    public class FormSample : ShiftEntityViewAndUpsertDTO, IHasAttentionSignals
    {
        public override string? ID { get; set; }

        [Required]
        public string? Name { get; set; }

        public string? City { get; set; }

        public string? Notes { get; set; }
    }
}
