# Lines Between Equipment - User Guide

## Overview

The **Lines Between Equipment** extension automatically draws detail lines in your Revit views to connect related equipment or building elements. This is useful for showing relationships, connections, or dependencies between components in your design.

The extension matches elements based on shared parameter values and creates visual connections between them.

## What Does It Do?

This tool:
- ✓ Automatically draws lines between matching elements
- ✓ Connects source equipment to destination equipment based on matching parameter values
- ✓ Optionally applies a specific line style to the created lines
- ✓ Can optionally delete previously created lines before redrawing
- ✓ Supports pattern matching using regular expressions for advanced filtering
- ✓ Works in plan views to show horizontal relationships

## Basic Workflow

1. **Prepare Your Model**: Ensure your equipment or elements have shared parameters that identify relationships
2. **Open a View**: Navigate to the plan view where you want to draw the lines
3. **Configure the Extension**: Select source elements, destination elements, and matching parameters
4. **Run**: Execute the extension to automatically draw lines between matching elements

## Step-by-Step Instructions

### Step 1: Select Your View
- **Use active view** (default): The extension will draw lines in whichever plan view is currently active
- **Use specific view**: Choose a particular plan view from the dropdown

### Step 2: Define Source Elements
The "Source elements" are the starting points for your lines. Use the element filter control to select:
- Equipment to connect from
- Filter by category (e.g., "Mechanical Equipment")
- Filter by parameters or other properties

*Example: All air handling units (AHU) in your model*

### Step 3: Define Destination Elements
The "Destination elements" are the endpoints for your lines. Use the element filter control to select:
- Equipment to connect to
- Same filtering options as source elements

*Example: All diffusers that receive air from the AHU*

### Step 4: Set Up Parameter Matching

#### Source Parameter
- **Purpose**: The parameter on source elements that identifies what they connect to
- **How to select**: Choose from the dropdown list of available parameters in your model
- **Requirements**: Must be a shared parameter with text values

*Example: "Equipment ID"*

#### Source Regex (Optional)
- **Purpose**: Extract only part of the parameter value for matching
- **When to use**: If your parameter contains extra information you need to filter out
- **Example**: If your parameter value is "AHU-01-North" but you only want to match on "01", use regex: `\d+`

#### Destination Parameter
- **Purpose**: The parameter on destination elements that identifies connections
- **How to select**: Choose from the dropdown list
- **Requirements**: Should contain values that match source parameter values

*Example: "Source Equipment ID"*

#### Destination Regex (Optional)
- **Purpose**: Extract only part of the destination parameter value
- **When to use**: Same as source regex - to match partial values

### Step 5: Choose Line Style (Optional)
- **Purpose**: Apply a specific line style/type to the created lines
- **Default**: If not selected, uses the default line style
- **Options**: All graphic styles available in your model

*Example: Select "Dashed" to make connection lines appear as dashed*

### Step 6: Delete Existing Lines (Optional)
- **Enabled by default**: Removes any previously created lines before drawing new ones
- **Disable if**: You want to keep old lines and add new ones
- **Note**: Only deletes lines created by this extension (tracked via metadata)

## Input Configuration Guide

### Element Collectors (Source & Destination)
The element collector controls let you filter which elements are included:

**Common Filtering Options:**
- **By Category**: Select "Walls", "Mechanical Equipment", "Plumbing Fixtures", etc.
- **By Family**: Filter to specific families within a category
- **By Type**: Filter to specific family types
- **By Name**: Search for elements by name pattern
- **By Parameters**: Filter based on parameter values

**Tips:**
- Click the filter icon to open advanced filtering options
- You can apply multiple filters (AND logic)
- Both source and destination elements should be in the same view

### Parameter Selection
Parameters appear in the dropdowns for both source and destination:

**Shared Parameters** (Recommended)
- User-defined parameters shared across projects
- Best for custom data like equipment IDs or connection codes
- Appears with icon and parameter name

**Project Parameters**
- Parameters specific to your project
- Can also be used but less flexible

**Built-in Parameters**
- Revit's standard parameters like "Mark", "Type", "Family"
- Limited but always available

## Common Use Cases

### Use Case 1: Connect Equipment to Diffusers
**Scenario**: Show which diffusers are served by each air handling unit

1. Source elements: Filter to "Mechanical Equipment" → "Air Handling Unit"
2. Destination elements: Filter to "Mechanical Equipment" → "Diffuser"
3. Source parameter: "Equipment ID"
4. Destination parameter: "Served By"
5. Result: Lines drawn from each AHU to all its diffusers

### Use Case 2: Show Plumbing Connections
**Scenario**: Connect fixtures to their supply branches

1. Source elements: All plumbing fixtures
2. Destination elements: All plumbing equipment/branches
3. Source parameter: "Connection ID"
4. Destination parameter: "Fixture IDs"
5. Result: Connection lines appear between related fixtures and equipment

### Use Case 3: Network/Power Distribution
**Scenario**: Show electrical connections with regex filtering

1. Source elements: All power panels
2. Destination elements: All electrical loads
3. Source parameter: "Panel ID" with regex to extract zone: `[A-Z]+`
4. Destination parameter: "Served By" with regex to extract zone: `[A-Z]+`
5. Result: Only zones that match are connected

## Understanding Regular Expressions

Regular expressions (regex) allow you to extract or match parts of parameter values.

### Common Regex Patterns

| Pattern | Meaning | Example |
|---------|---------|---------|
| `\d+` | One or more digits | "AHU-01-A" → extracts "01" |
| `[A-Z]+` | One or more uppercase letters | "Zone-A-01" → extracts "Zone" or "A" |
| `^[^-]+` | Text before first hyphen | "Equipment-Room1" → extracts "Equipment" |
| `\w+` | Any word character | "ID_123" → extracts "ID" and "123" |
| `.*` | Any character sequence | Matches entire value |

### Simple Examples

**Example 1**: Extract ID from "AHU-01-North-West"
- Regex: `\d+` (gets first number)
- Result: "01"

**Example 2**: Extract only letters from "Equip123ABC"
- Regex: `[A-Z]+`
- Result: "EQUIP" then "ABC"

**Note**: If regex doesn't match, the line is not drawn for that element pair.

## Tips & Troubleshooting

### No Lines Are Being Created

**Check these items:**
1. Are both source and destination element lists populated? (Check the message after running)
2. Do the parameters have matching values?
3. Are the elements in the currently selected view?
4. If using regex, is the pattern correct? (Test your regex separately)

### Lines Are Created But Fewer Than Expected

**Possible reasons:**
1. Not all destination elements are in your selected view
2. Parameter values don't match (check spelling, case sensitivity)
3. Regex pattern is filtering out values unexpectedly
4. Elements are at the same location (they won't connect if too close)

### Can't Find My Parameter

**Solutions:**
1. Ensure the parameter is a **Shared Parameter** (built-in parameters work but are limited)
2. The parameter must be bound to at least one element category
3. Refresh the list by closing and reopening the dialog
4. Check parameter spelling - it's case-sensitive

### Lines Are in Wrong View

**Solution:**
- Check "Use active view" is enabled, OR
- Verify the correct view is selected in the dropdown
- Ensure both source and destination elements exist in that view

### Previous Lines Weren't Deleted

**Solution:**
- Only lines created by this extension are deleted
- If lines were created differently, they won't be removed
- You can manually select and delete old lines, then re-run the extension

## Advanced Features

### Metadata Tracking
The extension automatically tags all created lines with metadata to track which lines it created. This allows it to safely delete only its own lines when "Delete existing lines" is enabled.

### Multi-View Support
When using "Use specific view" mode, you can run the extension multiple times on different views to create connection lines across your project.

### Performance Considerations
- Large element collections may take a moment to process
- The tool works best with 10-500 elements per category
- Very large models may require filtering to specific areas

## Results Message

After running, you'll see a message showing:
- Number of source elements found
- Number of destination elements found
- Number of lines created
- Line style applied (if any)

Example output:
```
Using line style Dashed
Found 5 destination elements
Found 3 source elements
8 lines created
```

## Limitations

- Lines are drawn in plan (XY plane only) - Z coordinates are ignored
- Elements at the same location won't connect (minimum distance: 0.02")
- Requires shared parameters for matching (or project parameters)
- Only works in plan views (not section/elevation views)
- Each run creates new lines (old ones can be auto-deleted)

## Keyboard Shortcut / Access

Once configured, save your settings as a favorite to quickly run the same operation again with a single click.

## Getting Help

If you encounter issues:
1. Check the Results message for specific errors
2. Verify all required fields are filled
3. Confirm elements exist in your selected view
4. Try with a simpler filter first (fewer elements)
5. Check parameter names and values match your data

## Summary Checklist

- [ ] View selected (active or specific)
- [ ] Source elements filtered
- [ ] Destination elements filtered
- [ ] Source parameter chosen
- [ ] Destination parameter chosen
- [ ] Line style selected (optional)
- [ ] Delete existing lines setting correct (optional)
- [ ] Regex patterns tested (if used)

Run the extension and check the results message for confirmation!
