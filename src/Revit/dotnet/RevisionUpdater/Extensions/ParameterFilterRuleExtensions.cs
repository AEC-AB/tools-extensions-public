namespace RevisionUpdater.Extensions;

public static class ParameterFilterRuleExtensions
{
#if R2023_OR_GREATER
    public static FilterRule CreateEqualsRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateEqualsRule(parameterId, value);
    }

    public static FilterRule CreateNotEqualsRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateNotEqualsRule(parameterId, value);
    }

    public static FilterRule CreateContainsRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateContainsRule(parameterId, value);
    }

    public static FilterRule CreateNotContainsRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateNotContainsRule(parameterId, value);
    }

    public static FilterRule CreateBeginsWithRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateBeginsWithRule(parameterId, value);
    }

    public static FilterRule CreateNotBeginsWithRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateNotBeginsWithRule(parameterId, value);
    }

    public static FilterRule CreateEndsWithRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateEndsWithRule(parameterId, value);
    }

    public static FilterRule CreateNotEndsWithRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateNotEndsWithRule(parameterId, value);
    }

    public static FilterRule CreateGreaterRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateGreaterRule(parameterId, value);
    }

    public static FilterRule CreateGreaterOrEqualRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateGreaterOrEqualRule(parameterId, value);
    }

    public static FilterRule CreateLessRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateLessRule(parameterId, value);
    }

    public static FilterRule CreateLessOrEqualRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateLessOrEqualRule(parameterId, value);
    }

#else

    public static FilterRule CreateEqualsRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateEqualsRule(parameterId, value, false);
    }

    public static FilterRule CreateNotEqualsRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateEqualsRule(parameterId, value, true);
    }

    public static FilterRule CreateContainsRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateContainsRule(parameterId, value, false);
    }

    public static FilterRule CreateNotContainsRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateContainsRule(parameterId, value, true);
    }

    public static FilterRule CreateBeginsWithRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateBeginsWithRule(parameterId, value, false);
    }

    public static FilterRule CreateNotBeginsWithRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateBeginsWithRule(parameterId, value, true);
    }

    public static FilterRule CreateEndsWithRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateEndsWithRule(parameterId, value, false);
    }

    public static FilterRule CreateNotEndsWithRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateEndsWithRule(parameterId, value, true);
    }

    public static FilterRule CreateGreaterRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateGreaterRule(parameterId, value, false);
    }

    public static FilterRule CreateGreaterOrEqualRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateGreaterOrEqualRule(parameterId, value, false);
    }

    public static FilterRule CreateLessRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateLessRule(parameterId, value, false);
    }

    public static FilterRule CreateLessOrEqualRule(this ElementId parameterId, string value)
    {
        return ParameterFilterRuleFactory.CreateLessOrEqualRule(parameterId, value, false);
    }
#endif
}