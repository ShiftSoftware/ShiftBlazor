using FluentValidation;
using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Reflection;

namespace ShiftSoftware.ShiftBlazor.Utils;

public class FormHelper
{
    public const string ParentDisabledName = "ParentDisabled";
    public const string ParentReadOnlyName = "ParentReadOnly";

    private static readonly ConcurrentDictionary<(Type Type, string Name), bool> _required = new();

    /// <summary>
    ///     True when the field has a [Required] attribute, or a NotEmpty or NotNull rule in the validator of its type.
    ///     The answer is kept for each type and field: every input asks when it is drawn, and finding a validator means
    ///     searching the whole assembly.
    /// </summary>
    public static bool IsRequired<T>(Expression<Func<T>> _for) =>
        _for?.Body is MemberExpression { Expression.Type: { } type, Member.Name: var name }
        && _required.GetOrAdd((type, name), static field => FindIsRequired(field.Type, field.Name));

    private static bool FindIsRequired(Type type, string name)
    {
        try
        {
            var isRequired = type.GetProperty(name)?.GetCustomAttribute<RequiredAttribute>() != null;
            
            if (isRequired) return isRequired;

            var assemblyScanner = AssemblyScanner
                .FindValidatorsInAssembly(type.Assembly)
                .FirstOrDefault(x => x.InterfaceType.GenericTypeArguments.First() == type);

            if (assemblyScanner != null)
            {
                var validator = Activator.CreateInstance(assemblyScanner.ValidatorType) as IValidator;
                var propertyRule = validator?
                        .CreateDescriptor()
                        .GetRulesForMember(name)
                        .FirstOrDefault();
                var RuleTypes = propertyRule?.Components.Select(x => x.Validator.GetType());

                isRequired = RuleTypes?.Any(x => x.Name.StartsWith("NotEmpty") || x.Name.StartsWith("NotNull")) ?? false;
            }

            return isRequired;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
