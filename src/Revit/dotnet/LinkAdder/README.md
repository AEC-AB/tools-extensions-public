# LinkAdder

**LinkAdder** is a Revit extension that makes it easy to add linked models to your Revit project. Whether you're working with local files on your computer or cloud-based models in BIM 360/ACC, LinkAdder streamlines the linking process with just a few clicks.

## What It Does

LinkAdder adds external Revit models (links) to your current project. This is useful when you want to:
- Reference structural, MEP, or architectural models alongside your own
- Collaborate with team members by linking their models into your project
- View multiple coordinated model views in one place

## How to Use

1. **Open your Revit model** - LinkAdder works on any open Revit project
2. **Specify the model to link** - Choose either:
   - A **local file** from your computer (browse for `.rvt` files)
   - A **cloud model** from BIM 360/ACC (provide the Project ID and Item ID)
3. **Choose placement method** - Select how the linked model should be positioned:
   - Center to Center
   - Internal Origin to Internal Origin
   - By Shared Coordinates
   - Project Base Point to Project Base Point
4. **Add the link** - LinkAdder automatically loads the model and places it in your project

## Features

- **Local & Cloud Support**: Link models from your local drive or directly from BIM 360/ACC cloud storage
- **Smart Duplicate Detection**: Prevents accidentally linking the same model twice
- **Multiple Placement Options**: Position linked models exactly how you need them
- **Region Support**: Works with both US and EMEA cloud regions for international teams

## Requirements

- Autodesk Revit (compatible with various versions)
- For cloud models: BIM 360/ACC account with project access
## Shared-coordinate placement

`Shared location name` selects the host model's project location. Leave it blank to use the current host location.

If the linked model has more than one project location, the task fails before shared-coordinate placement and rolls back its changes. Revit's link-creation API does not accept a named linked site, and its Location and Site dialog requires a selection. Add that link manually with automatic popup closing disabled, choose the intended site, then rerun the action. The task skips links that are already loaded.

Links with one project location use Revit's native shared-coordinate placement. The models must already share a coordinate system.
