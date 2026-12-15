namespace PreventDelete
{
    public static class ParameterFilterFactory
    {
        public static ElementFilter CreateParameterFilter(SharedParameterElement param, string? value, FilterRuleEnum filterRule)
        {
            value ??= "";

            Double.TryParse(value, out double res1);
            Int32.TryParse(value, out int res2);

            FilterRule parameterRule1;
            FilterRule parameterRule2;
            FilterRule parameterRule3;

            switch (filterRule)
            {
                case FilterRuleEnum.equals:
#if R2023_OR_LESS
                    parameterRule1 = ParameterFilterRuleFactory.CreateEqualsRule(param.Id, value, true);
                    if (res1 != 0)
                        parameterRule2 = ParameterFilterRuleFactory.CreateEqualsRule(param.Id, res1, 0.0);
                    else
                        parameterRule2 = parameterRule1;
                    parameterRule3 = ParameterFilterRuleFactory.CreateEqualsRule(param.Id, res2);
#else
                    parameterRule1 = ParameterFilterRuleFactory.CreateEqualsRule(param.Id, value);
                    parameterRule2 = parameterRule1;
                    parameterRule3 = parameterRule1;
#endif
                    break;

                case FilterRuleEnum.doesNotEqual:
#if R2023_OR_LESS
                    parameterRule1 = ParameterFilterRuleFactory.CreateNotEqualsRule(param.Id, value, true);
                    if (res1 != 0)
                        parameterRule2 = ParameterFilterRuleFactory.CreateNotEqualsRule(param.Id, res1, 0.0);
                    else
                        parameterRule2 = parameterRule1;
                    parameterRule3 = ParameterFilterRuleFactory.CreateNotEqualsRule(param.Id, res2);
#else
                    parameterRule1 = ParameterFilterRuleFactory.CreateNotEqualsRule(param.Id, value);
                    parameterRule2 = parameterRule1;
                    parameterRule3 = parameterRule1;
#endif
                    break;

                case FilterRuleEnum.contians:
#if R2023_OR_LESS
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateContainsRule(param.Id, value, true);
#else
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateContainsRule(param.Id, value);
#endif
                    break;

                case FilterRuleEnum.doesNotContains:
#if R2023_OR_LESS
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateNotContainsRule(param.Id, value, true);
#else
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateNotContainsRule(param.Id, value);
#endif
                    break;

                case FilterRuleEnum.beginsWith:
#if R2023_OR_LESS
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateBeginsWithRule(param.Id, value, true);
#else
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateBeginsWithRule(param.Id, value);
#endif
                    break;

                case FilterRuleEnum.doesNotBeginsWith:
#if R2023_OR_LESS
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateBeginsWithRule(param.Id, value, true);
#else
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateBeginsWithRule(param.Id, value);
#endif
                    break;

                case FilterRuleEnum.endsWith:
#if R2023_OR_LESS
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateEndsWithRule(param.Id, value, true);
#else
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateEndsWithRule(param.Id, value);
#endif
                    break;

                case FilterRuleEnum.doesNotEndsWith:
#if R2023_OR_LESS
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateNotEndsWithRule(param.Id, value, true);
#else
                    parameterRule1 = parameterRule2 = parameterRule3 = ParameterFilterRuleFactory.CreateNotEndsWithRule(param.Id, value);
#endif
                    break;

#if !R2019
                case FilterRuleEnum.hasAValue:
                    parameterRule1 = ParameterFilterRuleFactory.CreateHasValueParameterRule(param.Id);
                    parameterRule2 = parameterRule1;
                    parameterRule3 = parameterRule1;
                    break;

                case FilterRuleEnum.hasNoValue:
                    parameterRule1 = ParameterFilterRuleFactory.CreateHasNoValueParameterRule(param.Id);
                    parameterRule2 = parameterRule1;
                    parameterRule3 = parameterRule1;
                    break;

#endif

                case FilterRuleEnum.isGreaterThan:
#if R2023_OR_LESS
                    parameterRule1 = ParameterFilterRuleFactory.CreateGreaterRule(param.Id, value, true);
                    if (res1 != 0)
                        parameterRule2 = ParameterFilterRuleFactory.CreateGreaterRule(param.Id, res1, 0.0);
                    else
                        parameterRule2 = parameterRule1;
                    parameterRule3 = ParameterFilterRuleFactory.CreateGreaterRule(param.Id, res2);
#else
                    parameterRule1 = ParameterFilterRuleFactory.CreateGreaterRule(param.Id, value);
                    parameterRule2 = parameterRule1;
                    parameterRule3 = parameterRule1;
#endif
                    break;

                case FilterRuleEnum.isGreaterThanOrEqualTo:
#if R2023_OR_LESS
                    parameterRule1 = ParameterFilterRuleFactory.CreateGreaterOrEqualRule(param.Id, value, true);
                    if (res1 != 0)
                        parameterRule2 = ParameterFilterRuleFactory.CreateGreaterOrEqualRule(param.Id, res1, 0.0);
                    else
                        parameterRule2 = parameterRule1;
                    parameterRule3 = ParameterFilterRuleFactory.CreateGreaterOrEqualRule(param.Id, res2);
#else
                    parameterRule1 = ParameterFilterRuleFactory.CreateGreaterOrEqualRule(param.Id, value);
                    parameterRule2 = parameterRule1;
                    parameterRule3 = parameterRule1;
#endif
                    break;

                case FilterRuleEnum.isLessThan:
#if R2023_OR_LESS
                    parameterRule1 = ParameterFilterRuleFactory.CreateLessRule(param.Id, value, true);
                    if (res1 != 0)
                        parameterRule2 = ParameterFilterRuleFactory.CreateLessRule(param.Id, res1, 0.0);
                    else
                        parameterRule2 = parameterRule1;
                    parameterRule3 = ParameterFilterRuleFactory.CreateLessRule(param.Id, res2);
#else
                    parameterRule1 = ParameterFilterRuleFactory.CreateLessRule(param.Id, value);
                    parameterRule2 = parameterRule1;
                    parameterRule3 = parameterRule1;
#endif
                    break;

                case FilterRuleEnum.isLessThanOrEqualTo:
#if R2023_OR_LESS
                    parameterRule1 = ParameterFilterRuleFactory.CreateLessOrEqualRule(param.Id, value, true);
                    if (res1 != 0)
                        parameterRule2 = ParameterFilterRuleFactory.CreateLessOrEqualRule(param.Id, res1, 0.0);
                    else
                        parameterRule2 = parameterRule1;
                    parameterRule3 = ParameterFilterRuleFactory.CreateLessOrEqualRule(param.Id, res2);
#else
                    parameterRule1 = ParameterFilterRuleFactory.CreateLessOrEqualRule(param.Id, value);
                    parameterRule2 = parameterRule1;
                    parameterRule3 = parameterRule1;
#endif
                    break;

                default:
                    throw new Exception($"Unsupported filter rule: {filterRule}");
            }

            var pFilter = new ElementParameterFilter(parameterRule1);

            var filterList = new List<ElementFilter> { pFilter };

            if (res1 != 0)
            {
                var pFilter2 = new ElementParameterFilter(parameterRule2);
                filterList.Add(pFilter2);
            }

            if (res2 == 0 || res2 == 1)
            {
                var pFilter3 = new ElementParameterFilter(parameterRule3);
                filterList.Add(pFilter3);
            }

            var finalFilt = new LogicalOrFilter(filterList);

            return finalFilt;
        }
    }
}
