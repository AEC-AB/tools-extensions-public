# Set Links On Worksets And Pin Help files

## Overview
This macro moves Revit and IFC links to seperate worksets and make shure it's pinned.

Every workset get it's named by the link name and can be supplied with a prefix and suffix if needed.
You can also tick the checkbox to remove the file extension.

## Alternative prefix and suffix
If you want to group some links together a alternative prefix can be used. Links with alternative prefix is accepted as a valid workset name and is not corrected by the macro.

## User interface
![Arguments](SetLinksOnWorksetArguments.png)

## Outputs
When the macro is complete it outputs any link worksets that is empty, this happens if a link is removed from the model, it also outputs if any links has multiple instances.

![Arguments](ReportLinkEmptyWorksets.png)