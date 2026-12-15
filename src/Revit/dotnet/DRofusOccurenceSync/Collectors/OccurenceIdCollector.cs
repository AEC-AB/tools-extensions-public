
using CW.Assistant.Extensions.Revit.Extensions;

namespace DRofusOccurenceSync.Collectors
{
    internal class OccurenceIdCollector
    {
        private Action<string>? _log;

        internal Dictionary<int, ElementId> GetOccurenceIdMap(Document document, FilteredElementCollector collector,  InternalDefinition definition)
        {
            var result = new Dictionary<int, ElementId>();

            collector.WhereElementIsNotElementType().WherePasses(OccurenceIdFileter(definition.Id));

            using var elementIterator = collector.GetElementIterator();
            while (elementIterator.MoveNext())
            {
                using var element = elementIterator.Current;

                if (element is null) { _log?.Invoke("Element is null"); continue; };

                if (element.get_Parameter(definition) is not Parameter occurenceParameter)
                {  continue; };

                var value = occurenceParameter.GetParameterValueOrNull();

                if (string.IsNullOrEmpty(value)) { continue; }

                if (value is null) { _log?.Invoke($"Occurence value was null for element { element.Id}"); continue; };
                if (string.IsNullOrWhiteSpace(value)) { continue; };
                if (!int.TryParse(value, out var occurenceId)) { _log?.Invoke($"Could not pharse occurence id for element { element.Id}"); continue; };
                if (occurenceId < 1) { continue; };

                result[occurenceId] = element.Id;
            }

            return result;
        }

        internal void Initialize(Action<string> log)
        {
            _log = log;
        }

        private ElementFilter OccurenceIdFileter(ElementId parameterId)
        {
            var rules = new List<FilterRule>();
#if R2023_OR_GREATER
            rules.Add(ParameterFilterRuleFactory.CreateHasValueParameterRule(parameterId));
#else
            rules.Add(ParameterFilterRuleFactory.CreateGreaterRule(parameterId, string.Empty, false));
#endif

            return new ElementParameterFilter(rules);
        }
    }
}