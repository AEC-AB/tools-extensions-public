# Set Parameters Extension

## Overview

The **Set Parameters** extension allows you to efficiently update parameter values across multiple Revit elements at once. Whether you need to modify a single element or dozens, this extension streamlines the process with powerful filtering and selection options.

## Features

- **Flexible Element Selection**: Choose between current selection or filtered elements
- **Smart Parameter Selection**: Auto-populated parameter list from your model
- **Value Type Support**: Handles integer, decimal, and text values automatically
- **Unit Conversion**: Automatic conversion of decimal values to Revit's internal units
- **Read-Only Protection**: Safely skips read-only parameters

## How to Use

### Step 1: Choose Your Elements

You have two options for selecting which elements to update:

- **Use Current Selection**: Enable this to modify only the elements you've already selected in Revit
- **Use Filter**: Disable the checkbox to define a custom filter and select specific elements based on your criteria

### Step 2: Select a Parameter

Use the **Parameter** dropdown to choose which parameter you want to modify. The list displays all available parameters in your model, formatted as:

```
Parameter Name (Parameter Group)
```

### Step 3: Enter the New Value

In the **Value** field, enter the new value you want to set. The extension automatically handles:
- **Numbers**: For integer or decimal parameters
- **Text**: For text-based parameters
- **Unit Conversion**: Decimal values are automatically converted to Revit's internal units

### Step 4: Execute

Click **Run** to apply the parameter change to all selected elements.

## Examples

### Example 1: Update All Wall Heights
1. Filter elements to show only walls
2. Select parameter "Height (Constraints)"
3. Enter `12` (for 12 feet)
4. Run

### Example 2: Set Fire Rating on Selected Doors
1. Select your doors in Revit
2. Enable "Use current selection"
3. Select parameter "Fire Rating (Text)"
4. Enter `2-hour`
5. Run

### Example 3: Change Multiple Offset Values
1. Use filter to select relevant elements
2. Choose parameter "Offset (Constraints)"
3. Enter `0.5` (for 0.5 feet offset)
4. Run

## Tips & Tricks

- **Batch Operations**: Use filters to select multiple similar elements and update them simultaneously, saving time over individual edits
- **Verification**: After running, verify the changes in your Revit model to ensure values were applied correctly
- **Undo**: If something goes wrong, use Revit's Undo (Ctrl+Z) to revert changes

## Limitations

- **Read-Only Parameters**: The extension will skip any read-only parameters automatically
- **Type Matching**: The value you enter must be compatible with the parameter type (e.g., don't enter text in a numeric parameter)
- **Active Document**: You must have an active Revit document open to use this extension

## Troubleshooting

**No parameters appear in the dropdown**
- Ensure you have an active Revit document open
- Check that your model contains the parameters you're looking for

**Value didn't get applied**
- Verify the parameter isn't read-only
- Check that the value format matches the parameter type (number for numeric, text for text fields)
- Ensure elements were properly selected or filtered

**Error message appears**
- If no active document is open, open or activate a Revit model first
- Select at least one element before running the extension
