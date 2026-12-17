# AutoCAD Extensions: Platform Guide

This guide covers AutoCAD-specific patterns for writing extensions that integrate with Autodesk AutoCAD.

## Quick Reference

- **Extension interface:** `IAutoCADExtension<TArgs>`
- **Execution context:** `IAutoCADExtensionContext` with AutoCAD process document/database access
- **Database transactions:** Required for all model space modifications
- **Document locking:** Acquire a `DocumentLock` before writing to the active drawing
- **Supported versions:** AutoCAD 2020 and later

## Getting Started

See [Quick Start](../QUICK_START.md) for Args/Command basics. This guide covers AutoCAD-specific patterns.

## Document & Database Access

AutoCAD extensions work with the active document and its database.

### Database Transaction Pattern

Acquire the active document's lock before starting a database transaction. Keep both scopes open for every write, and commit only after all changes have succeeded.

```csharp
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using CW.Assistant.Extensions.AutoCAD;
using CW.Assistant.Extensions.Contracts;
using System.Threading;

public sealed class MyArgs
{
    public string Text { get; set; } = "Extension text";
}

public sealed class MyCommand : IAutoCADExtension<MyArgs>
{
    public IExtensionResult Run(
        IAutoCADExtensionContext context,
        MyArgs args,
        CancellationToken cancellationToken)
    {
        var document = Autodesk.AutoCAD.ApplicationServices.Application
            .DocumentManager.MdiActiveDocument;
        if (document is null)
        {
            return Result.Text.Failed("AutoCAD has no active drawing open");
        }

        if (context.IsDryRun)
        {
            return Result.Text.Succeeded("Dry run: text would be added to model space");
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var documentLock = document.LockDocument();
        using var transaction = document.Database.TransactionManager.StartTransaction();

        var blockTable = (BlockTable)transaction.GetObject(
            document.Database.BlockTableId,
            OpenMode.ForRead);
        var modelSpace = (BlockTableRecord)transaction.GetObject(
            blockTable[BlockTableRecord.ModelSpace],
            OpenMode.ForWrite);

        using var text = new DBText
        {
            Position = Point3d.Origin,
            TextString = args.Text,
        };
        modelSpace.AppendEntity(text);
        transaction.AddNewlyCreatedDBObject(text, true);

        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();

        return Result.Text.Succeeded("Added text to model space");
    }
}
```

Do not release the document lock before the transaction finishes.

## Selection & Filtering

*(Content to be added based on AutoCAD selection patterns)*

---

For comprehensive reference, see [Args Developer Guide](../ARGS_DEVELOPER_GUIDE.md).
