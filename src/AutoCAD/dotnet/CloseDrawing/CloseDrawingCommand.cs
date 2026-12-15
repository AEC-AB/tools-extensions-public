namespace CloseDrawing;

public class CloseDrawingCommand : IAutoCADExtension<CloseDrawingArgs>
{
    public IExtensionResult Run(IAutoCADExtensionContext context, CloseDrawingArgs args, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc is null)
                return Result.Text.Failed("AutoCAD has no active drawing open");

            // Acquire a lock to ensure the document is active and stable, but do NOT close it
            // while the lock is being disposed (can cause eNoDocument on DocumentLock.Dispose).
            using (doc.LockDocument())
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Re-check while locked.
                if (Application.DocumentManager.MdiActiveDocument is null)
                    return Result.Text.Failed("AutoCAD has no active drawing open");
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (args.Save)
            {
                // Save to the existing path and close.
                doc.CloseAndSave(doc.Name);
                return Result.Text.Succeeded("Active drawing saved and closed");
            }

            // Close/discard AFTER the lock is released.
            doc.CloseAndDiscard();
            return Result.Text.Succeeded("Active drawing closed without saving");
        }
        catch (OperationCanceledException)
        {
            return Result.Text.Failed("Operation cancelled");
        }
        catch (Autodesk.AutoCAD.Runtime.Exception ex)
        {
            return Result.Text.Failed($"Failed to close active drawing: {ex.ErrorStatus}");
        }
        catch (System.Exception ex)
        {
            return Result.Text.Failed($"Failed to close active drawing: {ex.Message}");
        }
    }
}