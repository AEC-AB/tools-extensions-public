using Macro.Revit;

namespace CopyParametersFromLinkedMassToElements;

public class CopyParametersFromLinkedMassToElementsCommand : IRevitExtension<CopyParametersFromLinkedMassToElementsArgs>
{
    public IExtensionResult Run(IRevitExtensionContext context, CopyParametersFromLinkedMassToElementsArgs args, CancellationToken cancellationToken)
    {
        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document is null)
            return Result.Text.Failed("Revit has no active model open");

        using var rvtLink = document.GetElement(args.Link) as RevitLinkInstance;

        if (rvtLink is null)
            return Result.Text.Failed("Could not find the specified Revit link in the model");

        var linkDoc = rvtLink.GetLinkDocument();
        var linkTransform = rvtLink.GetTotalTransform();

        using var transaction = new Transaction(document, "CopyParametersFromLinkedMassToElements");
        transaction.Start();

        using var linkMasses = new FilteredElementCollector(linkDoc).OfCategory(BuiltInCategory.OST_Mass).WhereElementIsNotElementType();
        using var linkMassesIterator = linkMasses.GetElementIterator();

        while (linkMassesIterator.MoveNext())
        {
            using var mass = linkMassesIterator.Current;

            if (mass is null)
                continue;

            using var omParam = GetParameter(mass, args.Parameter);

            if(omParam is null)
                continue;

            var omParamValue = omParam.GetParameterValueOrNull() ?? string.Empty;

            using var geos = mass.get_Geometry(new Options());

            foreach (var geo in geos)
            {
                if (geo is not Solid geoSolid)
                    continue;

                if (geoSolid.Volume == 0)
                    continue;

                var geoTrans = SolidUtils.CreateTransformed(geoSolid, linkTransform);

                var solidFilt = new ElementIntersectsSolidFilter(geoTrans);
                using var clashingEles = new FilteredElementCollector(document).WhereElementIsNotElementType().WherePasses(solidFilt);
                using var clashingIterator = clashingEles.GetElementIterator();

                while (clashingIterator.MoveNext())
                {
                    using var clashingEle = clashingIterator.Current;

                    if (clashingEle is null) continue;

                    using var eleOmParam = clashingEle.LookupParameter(omParam.Definition.Name);

                    if(eleOmParam is null)
                        continue;
                    eleOmParam.Set(omParamValue);
                }
            }
        }

        transaction.Commit();

        return Result.Empty.Succeeded();
    }

    private static Parameter? GetParameter(Element element, string parameterName)
    {
        return element.GetParameterByNameOrId(parameterName);
    }
}