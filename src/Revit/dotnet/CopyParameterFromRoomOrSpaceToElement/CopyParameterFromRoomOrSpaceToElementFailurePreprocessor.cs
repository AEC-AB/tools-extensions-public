namespace CopyParameterFromRoomOrSpaceToElement
{
    internal class CopyParameterFromRoomOrSpaceToElementFailurePreprocessor : IFailuresPreprocessor
    {
        public string Message => string.Join(Environment.NewLine, Failures);
        public List<string> Failures { get; } = new List<string>();

        public FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor)
        {
            var messages = failuresAccessor.GetFailureMessages();

            foreach (var message in messages)
            {
                var description = message.GetDescriptionText();
                if (!string.IsNullOrEmpty(description) && !Failures.Contains(description))
                    Failures.Add(description);
                var severity = message.GetSeverity();
                var hasResolutions = message.HasResolutions();

                if (severity != FailureSeverity.Error && severity != FailureSeverity.DocumentCorruption && hasResolutions)
                {
                    failuresAccessor.ResolveFailure(message);
                    continue;
                }

                if (severity != FailureSeverity.Error && severity != FailureSeverity.DocumentCorruption && !hasResolutions)
                {
                    failuresAccessor.DeleteWarning(message);
                    continue;
                }
            }

            return FailureProcessingResult.Continue;
        }

        internal static CopyParameterFromRoomOrSpaceToElementFailurePreprocessor Attach(Transaction transaction)
        {
            var failurePreprocessor = new CopyParameterFromRoomOrSpaceToElementFailurePreprocessor();
            var options = transaction.GetFailureHandlingOptions();
            options.SetFailuresPreprocessor(failurePreprocessor);
            transaction.SetFailureHandlingOptions(options);

            return failurePreprocessor;
        }
    }
}