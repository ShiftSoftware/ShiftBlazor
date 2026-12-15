using System.ComponentModel.DataAnnotations;
using FluentValidation;
using ShiftSoftware.ShiftBlazor.Utils;

namespace ShiftSoftware.ShiftBlazor.Tests.Utils;

public class FormHelperTests
{
    public class CountedItem
    {
        public string? Name { get; set; }
        public string? City { get; set; }
        [Required] public string? Phone { get; set; }
    }

    public class OtherItem
    {
        public string? Name { get; set; }
    }

    public class CountedValidator : AbstractValidator<CountedItem>
    {
        public static int Built;

        public CountedValidator()
        {
            Interlocked.Increment(ref Built);
            RuleFor(x => x.Name).NotEmpty();
            RuleFor(x => x.City).MaximumLength(5);
        }
    }

    /// <summary>Every input asks this again when the form is drawn, so the validator must not be built each time.</summary>
    [Fact]
    public void ShouldBuildTheValidatorOncePerField()
    {
        var first = new CountedItem();
        var second = new CountedItem();

        for (var i = 0; i < 5; i++)
        {
            Assert.True(FormHelper.IsRequired(() => first.Name));
            Assert.True(FormHelper.IsRequired(() => second.Name));
            Assert.False(FormHelper.IsRequired(() => first.City));
        }

        Assert.Equal(2, CountedValidator.Built);
    }

    [Fact]
    public void ShouldNotMixUpTheSameNameOnTwoTypes()
    {
        var item = new CountedItem();
        var other = new OtherItem();

        Assert.True(FormHelper.IsRequired(() => item.Phone));
        Assert.True(FormHelper.IsRequired(() => item.Name));
        Assert.False(FormHelper.IsRequired(() => other.Name));
    }
}
