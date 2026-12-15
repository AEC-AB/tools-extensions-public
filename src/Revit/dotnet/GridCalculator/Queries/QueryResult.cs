
using GridCalculator.Enums;

namespace GridCalculator.Queries
{
    public abstract class QueryResult
    {
        public abstract string Name { get; set; }

        public string? Message { get; set; }

        public ResultStatus ResultStatus { get; set; }

        public virtual string Summary => GetSummary();

        private string GetSummary()
        {
            return $"{Name} {ResultStatus}";
        }
    }
}