using System.Linq.Expressions;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Xbim.Common;
using Xbim.Common.Step21;
using Xbim.IDS.Validator.Common.Interfaces;
using Xbim.IDS.Validator.Core;
using Xbim.IDS.Validator.Core.Binders;
using Xbim.IDS.Validator.Core.Extensions;
using Xbim.IDS.Validator.Core.Helpers;
using Xbim.Ifc4.Interfaces;
using Xbim.InformationSpecifications;
using static Xbim.InformationSpecifications.RequirementCardinalityOptions;

namespace IdsValidator;

// Copyright xbim Ltd and contributors. Adapted under AGPL-3.0-only; see DEVELOPMENT.md for provenance.
public sealed class StandardEntityBinder(ILogger<IfcTypeFacetBinder> logger) : IfcTypeFacetBinder(logger)
{
    public override void ValidateEntity(IPersistEntity item, IfcTypeFacet facet, Cardinality cardinality, IdsValidationResult result)
    {
        if (Model.SchemaVersion != XbimSchemaVersion.Ifc2X3 || item is not IIfcObject occurrence)
        { base.ValidateEntity(item, facet, cardinality, result); return; }
        var mapped = SchemaTypeMap.Ifc2x3TypeMap.FirstOrDefault(m => facet.IfcType!.IsSatisfiedBy(m.Key) &&
            item.ExpressType.ExpressNameUpper == m.Value.ElementType.Name.ToUpperInvariant() &&
            occurrence.IsTypedBy.Any(r => r.RelatingType.ExpressType.ExpressNameUpper == m.Value.DefiningType.Name.ToUpperInvariant()));
        if (mapped.Key is null) { base.ValidateEntity(item, facet, cardinality, result); return; }
        var native = new IdsValidationResult(item, null, true);
        base.ValidateEntity(item, facet, cardinality, native);
        var context = CreateValidationContext(cardinality, facet);
        foreach (var message in native.Messages)
        {
            var current = message;
            if (message.ValidatedField == nameof(IfcTypeFacet.IfcType))
                current = facet.IfcType!.ExpectationIsSatisifedBy(mapped.Key, context, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance)
                    ? ValidationMessage.Success(context, f => f.IfcType!, mapped.Key, "IFC2X3 occurrence/type mapping matched", item)
                    : ValidationMessage.Failure(context, f => f.IfcType!, mapped.Key, "IFC2X3 occurrence/type mapping prohibited", item);
            switch (current.Status)
            {
                case ValidationStatus.Pass: result.MarkSatisified(current); break;
                case ValidationStatus.Fail: result.Fail(current); break;
                default: result.FailWithError(current); break;
            }
        }
    }
}

public sealed class StandardPropertyBinder(ILogger<PsetFacetBinder> logger, IValueMapper mapper) : PsetFacetBinder(logger, mapper)
{
    private static bool IsResource(IPersistEntity entity) => entity is IIfcMaterialDefinition or IIfcProfileDef or Xbim.Ifc2x3.MaterialResource.IfcMaterial;

    public override Expression BindSelectionExpression(Expression expression, IfcPropertyFacet facet)
    {
        var candidates = Model.Instances.OfType<IIfcObjectDefinition>().Cast<IPersistEntity>()
            .Concat(Model.Instances.Where(IsResource));
        return Expression.Constant(FilterCandidates(candidates, facet), typeof(IEnumerable<IPersistEntity>));
    }

    public override Expression BindWhereExpression(Expression expression, IfcPropertyFacet facet) =>
        Expression.Call(Expression.Constant(this), nameof(FilterCandidates), Type.EmptyTypes,
            Expression.Convert(expression, typeof(IEnumerable<IPersistEntity>)), Expression.Constant(facet));

    public IEnumerable<IPersistEntity> FilterCandidates(IEnumerable<IPersistEntity> candidates, IfcPropertyFacet facet) => candidates.Where(e => Matches(e, facet));

    private bool Matches(IPersistEntity entity, IfcPropertyFacet facet)
    {
        var result = new IdsValidationResult(entity, null);
        ValidateEntity(entity, facet, Cardinality.Expected, result);
        return result.ValidationStatus == ValidationStatus.Pass;
    }

    public override void ValidateEntity(IPersistEntity item, IfcPropertyFacet facet, Cardinality cardinality, IdsValidationResult result)
    {
        var context = CreateValidationContext(cardinality, facet);
        var positiveContext = CreateValidationContext(Cardinality.Expected, facet);
        var nativeSets = IsResource(item) ? [] : OrdinaryDefinitions(item)
            .Where(s => s is not IIfcPropertySet && facet.PropertySetName!.IsSatisfiedBy(s.Name.ToString()))
            .GroupBy(s => s.Name.ToString(), StringComparer.Ordinal).ToArray();
        foreach (var nativeSet in nativeSets) ValidateNativeSet(item, nativeSet, facet, cardinality, result);
        var sets = PropertySets(item).Where(s => facet.PropertySetName!.IsSatisfiedBy(s.Name)).ToArray();
        if (sets.Length == 0)
        {
            if (nativeSets.Length > 0) return;
            var absent = cardinality == Cardinality.Expected
                ? ValidationMessage.Failure(context, f => f.PropertySetName!, null, "No matching property set", item)
                : ValidationMessage.Success(context, f => f.PropertySetName!, null, "Optional or prohibited property set absent", item);
            Mark(result, absent); return;
        }
        foreach (var set in sets)
        {
            var properties = set.Properties.Where(p => facet.PropertyName!.IsSatisfiedBy(p.Name.ToString())).ToArray();
            if (properties.Length == 0)
            {
                Mark(result, cardinality == Cardinality.Expected
                    ? ValidationMessage.Failure(context, f => f.PropertyName!, null, "No matching property in " + set.Name, item)
                    : ValidationMessage.Success(context, f => f.PropertyName!, null, "Optional or prohibited property absent", item));
                continue;
            }
            foreach (var property in properties)
            {
                if (cardinality == Cardinality.Prohibited && facet.PropertyValue.IsNullOrEmpty())
                {
                    Mark(result, ValidationMessage.Failure(context, f => f.PropertyName!, property.Name, "Property must not exist, even when empty", property));
                    continue;
                }
                var values = Values(property).ToArray();
                if (values.Length == 0 && cardinality == Cardinality.Optional)
                { Mark(result, ValidationMessage.Success(context, f => f.PropertyName!, null, "Optional null property absent", property)); continue; }
                bool populated = false, matched = false;
                var range = HasRange(facet);
                var allMatched = true;
                foreach (var value in values)
                {
                    var actual = NormalisedValue(value);
                    var valueExpected = cardinality != Cardinality.Prohibited || !facet.PropertyValue.IsNullOrEmpty();
                    populated |= IsValueRelevant(actual) == valueExpected;
                    var matches = ValueSatifiesConstraint(facet, actual, positiveContext);
                    allMatched &= matches;
                    if (matches)
                    {
                        matched = true;
                        var validType = string.IsNullOrEmpty(facet.DataType) || ValidateDataType(context, result, value.Value, facet.DataType);
                        if (validType && !range) break;
                    }
                }
                if (range) matched = values.Length > 0 && allMatched && BoundedRangeIsComplete(property, facet);
                else if (property is IIfcPropertyBoundedValue bounded &&
                    facet.PropertyValue?.AcceptedValues is { Count: 1 } accepted && accepted[0] is ExactConstraint exact &&
                    double.TryParse(exact.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var target))
                {
                    var lower = bounded.LowerBoundValue is null ? (double?)null : Convert.ToDouble(NormalisedValue(new(bounded.LowerBoundValue, bounded.Unit)), CultureInfo.InvariantCulture);
                    var upper = bounded.UpperBoundValue is null ? (double?)null : Convert.ToDouble(NormalisedValue(new(bounded.UpperBoundValue, bounded.Unit)), CultureInfo.InvariantCulture);
                    matched = (lower.HasValue || upper.HasValue) &&
                        (!lower.HasValue || target >= lower.Value || ValueSatifiesConstraint(facet, lower.Value, positiveContext)) &&
                        (!upper.HasValue || target <= upper.Value || ValueSatifiesConstraint(facet, upper.Value, positiveContext));
                    if (!string.IsNullOrEmpty(facet.DataType))
                        foreach (var value in values) ValidateDataType(context, result, value.Value, facet.DataType);
                }
                Mark(result, populated
                    ? ValidationMessage.Success(context, f => f.PropertyName!, property.Name, "Property provided in " + set.Name, property)
                    : ValidationMessage.Failure(context, f => f.PropertyName!, property.Name, "Property absent or prohibited in " + set.Name, property));
                var actualValues = Evidence(values);
                var valueSatisfied = cardinality == Cardinality.Prohibited ? !matched : matched;
                Mark(result, valueSatisfied
                    ? ValidationMessage.Success(context, f => f.PropertyValue!, actualValues, "Property value matched", property)
                    : ValidationMessage.Failure(context, f => f.PropertyValue!, actualValues, "Property value did not match", property));
            }
        }
    }

    private static bool HasRange(IfcPropertyFacet facet) => facet.PropertyValue?.AcceptedValues?.OfType<RangeConstraint>().Any() == true;

    private static bool BoundedRangeIsComplete(IIfcSimpleProperty property, IfcPropertyFacet facet)
    {
        if (property is not IIfcPropertyBoundedValue bounded) return true;
        var ranges = facet.PropertyValue?.AcceptedValues?.OfType<RangeConstraint>() ?? [];
        return !ranges.Any(r => (!string.IsNullOrEmpty(r.MinValue) && bounded.LowerBoundValue is null) ||
            (!string.IsNullOrEmpty(r.MaxValue) && bounded.UpperBoundValue is null));
    }

    private void ValidateNativeSet(IPersistEntity item, IGrouping<string?, IIfcPropertySetDefinition> sets,
        IfcPropertyFacet facet, Cardinality cardinality, IdsValidationResult result)
    {
        var nativeFacet = new IfcPropertyFacet { PropertySetName = sets.Key ?? "", PropertyName = facet.PropertyName,
            PropertyValue = facet.PropertyValue, DataType = facet.DataType };
        var native = new IdsValidationResult(item, null, true);
        base.ValidateEntity(item, nativeFacet, cardinality, native);
        foreach (var message in native.Messages.Where(m => m.EntityAffected is not IIfcPropertySet and not IIfcSimpleProperty &&
            !(m.ValidatedField == nameof(IfcPropertyFacet.DataType) && m.EntityAffected is IIfcValue)))
        {
            message.Clause = facet;
            if (message.ValidatedField == nameof(IfcPropertyFacet.PropertySetName)) message.ExpectedResult = facet.PropertySetName;
            Mark(result, message);
        }
        var context = CreateValidationContext(cardinality, facet);
        if (!string.IsNullOrEmpty(facet.DataType))
        foreach (var value in sets.OfType<IIfcElementQuantity>().SelectMany(s => s.Quantities)
            .GroupBy(q => q.Name.ToString(), StringComparer.Ordinal).Select(g => g.First())
            .Where(q => facet.PropertyName!.IsSatisfiedBy(q.Name.ToString()))
            .Select(UnwrapQuantity).OfType<IIfcValue>())
            ValidateDataType(context, result, value, facet.DataType);
    }

    private static IEnumerable<IIfcPropertySetDefinition> OrdinaryDefinitions(IPersistEntity item) => item switch
    {
        IIfcObject obj => obj.IsDefinedBy.Select(r => r.RelatingPropertyDefinition).OfType<IIfcPropertySetDefinition>()
            .Concat(obj.IsTypedBy.Take(1).SelectMany(r => r.RelatingType.HasPropertySets)),
        IIfcTypeObject type => type.HasPropertySets,
        IIfcContext context => context.IsDefinedBy.Select(r => r.RelatingPropertyDefinition).OfType<IIfcPropertySetDefinition>(),
        _ => []
    };

    private string Evidence(IEnumerable<PropertyValue> values) =>
        string.Join(",", values.Select(v => Convert.ToString(NormalisedValue(v), CultureInfo.InvariantCulture)));

    private object NormalisedValue(PropertyValue value)
    {
        var unit = value.Unit ?? PropertyUnits.ProjectUnit(value.Value, Model.Instances.OfType<IIfcProject>().FirstOrDefault()?.UnitsInContext);
        return unit is null ? GetNormalisedValue(value.Value) : PropertyUnits.ToSi(value.Value, unit);
    }

    private IEnumerable<(string Name, IEnumerable<IIfcSimpleProperty> Properties)> PropertySets(IPersistEntity entity)
    {
        if (Model.SchemaVersion == XbimSchemaVersion.Ifc2X3 && entity is Xbim.Ifc2x3.MaterialResource.IfcMaterial material)
        {
            foreach (var p in Model.Instances.OfType<Xbim.Ifc2x3.MaterialPropertyResource.IfcExtendedMaterialProperties>().Where(p => p.Material == material))
                yield return (p.Name.ToString(), p.ExtendedProperties.OfType<IIfcSimpleProperty>());
        }
        else if (entity is IIfcMaterialDefinition definition)
        {
            foreach (var p in definition.HasProperties) yield return (p.Name.ToString() ?? "", p.Properties.OfType<IIfcSimpleProperty>());
        }
        else if (entity is IIfcProfileDef profile)
        {
            foreach (var p in Model.Instances.OfType<IIfcProfileProperties>().Where(p => p.ProfileDefinition == profile))
                yield return (p.Name.ToString() ?? "", p.Properties.OfType<IIfcSimpleProperty>());
        }
        else
        {
            foreach (var group in OrdinaryDefinitions(entity).OfType<IIfcPropertySet>().GroupBy(s => s.Name.ToString(), StringComparer.Ordinal))
                yield return (group.Key ?? "", group.SelectMany(s => s.HasProperties).OfType<IIfcSimpleProperty>()
                    .GroupBy(p => p.Name.ToString(), StringComparer.Ordinal).Select(g => g.First()));
        }
    }

    private readonly record struct PropertyValue(IIfcValue Value, IIfcUnit? Unit);

    private static IEnumerable<PropertyValue> Values(IIfcSimpleProperty property) => property switch
    {
        IIfcPropertySingleValue p => p.NominalValue is null ? [] : [new(p.NominalValue, p.Unit)],
        IIfcPropertyEnumeratedValue p => p.EnumerationValues.Select(v => new PropertyValue(v, p.EnumerationReference?.Unit)),
        IIfcPropertyListValue p => p.ListValues.Select(v => new PropertyValue(v, p.Unit)),
        IIfcPropertyTableValue p => p.DefinedValues.Select(v => new PropertyValue(v, p.DefinedUnit))
            .Concat(p.DefiningValues.Select(v => new PropertyValue(v, p.DefiningUnit))),
        IIfcPropertyBoundedValue p => new[] { p.LowerBoundValue, p.UpperBoundValue, p.SetPointValue }.OfType<IIfcValue>()
            .Select(v => new PropertyValue(v, p.Unit)),
        _ => []
    };
    private static void Mark(IdsValidationResult result, ValidationMessage message)
    {
        if (message.Status == ValidationStatus.Pass) result.MarkSatisified(message);
        else if (message.Status == ValidationStatus.Fail) result.Fail(message);
        else result.FailWithError(message);
    }
}

public sealed class StandardMaterialBinder(ILogger<MaterialFacetBinder> logger) : MaterialFacetBinder(logger)
{
    public override Expression BindWhereExpression(Expression expression, MaterialFacet facet)
    {
        // Property/resource and attribute selections may expose a heterogeneous stream.
        // Material associations only apply to object definitions; retain native filtering.
        var objects = Expression.Call(typeof(Enumerable), nameof(Enumerable.OfType), [typeof(IIfcObjectDefinition)], expression);
        return base.BindWhereExpression(objects, facet);
    }
}

public sealed class StandardClassificationBinder(ILogger<IfcClassificationFacetBinder> logger) : IfcClassificationFacetBinder(logger)
{
    public override Expression BindWhereExpression(Expression expression, IfcClassificationFacet facet)
    {
        var objects = Expression.Call(typeof(Enumerable), nameof(Enumerable.OfType), [typeof(IIfcObjectDefinition)], expression);
        return base.BindWhereExpression(objects, facet);
    }
}

public sealed class StandardPartOfBinder(ILogger<PartOfFacetBinder> logger) : PartOfFacetBinder(logger)
{
    public override Expression BindWhereExpression(Expression expression, PartOfFacet facet)
    {
        var objects = Expression.Call(typeof(Enumerable), nameof(Enumerable.OfType), [typeof(IIfcObjectDefinition)], expression);
        return Expression.Call(Expression.Constant(this), nameof(FilterCandidates), Type.EmptyTypes, objects, Expression.Constant(facet));
    }

    public IEnumerable<IIfcObjectDefinition> FilterCandidates(IEnumerable<IIfcObjectDefinition> candidates, PartOfFacet facet) =>
        candidates.Where(item =>
        {
            var result = new IdsValidationResult(item, null);
            base.ValidateEntity(item, facet, Cardinality.Expected, result);
            return result.ValidationStatus == ValidationStatus.Pass;
        });
}

public sealed class StandardAttributeBinder(ILogger<AttributeFacetBinder> logger, IValueMapper mapper) : AttributeFacetBinder(logger, mapper)
{
    public override Expression BindSelectionExpression(Expression expression, AttributeFacet facet) => Model.SchemaVersion == XbimSchemaVersion.Ifc2X3
        ? Expression.Constant(FilterCandidates(Model.Instances, facet), typeof(IEnumerable<IPersistEntity>))
        : base.BindSelectionExpression(expression, facet);

    public override Expression BindWhereExpression(Expression expression, AttributeFacet facet) =>
        Expression.Call(Expression.Constant(this), nameof(FilterCandidates), Type.EmptyTypes,
            Expression.Convert(expression, typeof(IEnumerable<IPersistEntity>)), Expression.Constant(facet));

    public IEnumerable<IPersistEntity> FilterCandidates(IEnumerable<IPersistEntity> candidates, AttributeFacet facet) => candidates.Where(e =>
    {
        var result = new IdsValidationResult(e, null);
        ValidateEntity(e, facet, Cardinality.Expected, result);
        return result.ValidationStatus == ValidationStatus.Pass;
    });
}
