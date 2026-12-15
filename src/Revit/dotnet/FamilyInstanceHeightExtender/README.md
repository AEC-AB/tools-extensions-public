# Family Instance Height Extender

## Description

The Family Instance Height Extender is a Revit extension that automatically adjusts the height of family instances to reach floors or ceilings above them. Using advanced 3D raycasting technology, the extension detects the nearest floor surface above each family instance and updates the height parameter accordingly. This tool is particularly useful for elements like studs, columns, or partitions that need to extend from one level to another, saving significant time compared to manual parameter adjustments.

## Configuration

- **Family Name**: Select the family type whose instances you want to adjust. Use the dropdown to choose from all families loaded in your current Revit project. This determines which elements will be processed by the extension.

- **Distance to Above Parameter Name**: Enter the name of the instance parameter that controls the height extending upward. This parameter will be updated with the calculated distance from the element's insertion point to the floor above. Common examples might be "Height" or "Top Offset".

- **Distance to Below Parameter Name**: Enter the name of the instance parameter that controls the distance to the floor below. This parameter will be updated with the calculated distance downward to the nearest floor surface. This is useful for elements that need to track their position relative to the floor beneath them.

- **Max Extension Height**: Set the maximum height (in millimeters) that elements can extend. Default value is 6000 mm. This safety limit prevents the extension from creating unrealistic heights if no floor is detected nearby or if floors are very far apart. Any distance greater than this limit will be ignored.

## Functionality

### Description

The extension works by performing the following steps:

1. **Validates Prerequisites**: Checks that a Revit document is open and that the current active view is a 3D view (required for raycasting).

2. **Collects Family Instances**: Finds all instances of the specified family in the current document.

3. **Raycasting Detection**: For each family instance:
   - Determines the instance's location point
   - Casts a ray upward (or downward for floor distance) from 0.5 units above the insertion point
   - Searches for the nearest Floor element intersecting the ray
   - Measures the distance to that intersection point

4. **Applies Safety Checks**:
   - Ignores intersections closer than 0.5 units (to avoid detecting the element's own level)
   - Respects the maximum height limit configured
   - Only updates parameters if the calculated value differs from the current value

5. **Updates Parameters**: Sets the specified height parameters with the calculated distances.

6. **Commits Changes**: All modifications are wrapped in a single transaction for easy undo.

### How to Use

1. **Prerequisites**:
   - Open a Revit project with family instances you want to adjust
   - Ensure your family instances have the height parameters you want to update
   - Switch to a 3D view before running the extension

2. **Configuration**:
   - Select the family name from the dropdown
   - Enter the parameter name that controls upward height extension
   - (Optional) Enter the parameter name for downward distance to floor
   - (Optional) Adjust the maximum extension height if needed (default: 6000 mm)

3. **Execution**:
   - Run the extension from Assistant
   - The extension will process all instances of the selected family
   - You'll receive a success message when complete

4. **Verification**:
   - Check a few family instances to verify their height parameters were updated
   - Use Undo if the results aren't as expected
   - Adjust configuration and re-run if necessary

## Troubleshooting

### Issue 1: "Active view is not a 3D view" Error

- **Causes**: The extension requires a 3D view to perform raycasting. You may be in a plan view, elevation, section, or schedule.
- **Solution**: Switch to any 3D view in Revit before running the extension. The default "{3D}" view or any custom 3D view will work.
- **Resources**: [Revit 3D Views Documentation](https://www.autodesk.com/learn/ondemand/tutorial/views-and-3d-views-in-revit)

### Issue 2: Height Parameters Not Updating

- **Causes**:
  - The parameter name may be spelled incorrectly or doesn't exist in the family
  - The parameter may be a type parameter instead of an instance parameter
  - No floor was detected above the element within the maximum height range
- **Solution**:
  - Verify the exact parameter name in the family's properties (case-sensitive)
  - Ensure the parameter is an instance parameter, not a type parameter
  - Check that there are floor elements above the family instances
  - Increase the "Max Extension Height" if floors are very far apart
- **Resources**: Check the Revit element properties to confirm parameter names

### Issue 3: Some Instances Are Skipped

- **Causes**:
  - The element's location is not a point-based location (e.g., line-based families)
  - No floor is detected within the search range
  - The distance to floor is less than 0.5 units or greater than the max height
- **Solution**:
  - This extension only works with point-based family instances
  - Ensure floor elements exist above the instances
  - Verify the maximum height setting is appropriate for your building
- **Resources**: N/A

## FAQ

- **Q: When should I use this extension?**
  - **A: This extension is ideal when you have many family instances (like studs, columns, or partitions) that need to extend from one level to the floor or ceiling above. Instead of manually measuring and entering height values, the extension automatically calculates and applies the correct heights based on the actual geometry in your model.**

- **Q: Does this work with linked models?**
  - **A: Yes! The raycasting detection includes linked Revit models (FindReferencesInRevitLinks = true), so it can detect floors in linked architectural models when working in a structural or MEP model.**

- **Q: What units does the Max Extension Height use?**
  - **A: The Max Extension Height is specified in millimeters. The default value of 6000 mm equals 6 meters or approximately 19.7 feet. The extension automatically converts this to Revit's internal units (feet) when performing calculations.**

- **Q: Can I use this for multiple families at once?**
  - **A: Currently, you need to run the extension separately for each family type. However, you can set up multiple tasks in Assistant to process different families in sequence as part of an automated workflow.**

- **Q: What happens if I enter a parameter name that doesn't exist?**
  - **A: The extension will safely skip instances that don't have the specified parameter. No error will occur, but those instances won't be modified. Make sure the parameter name exactly matches the parameter in your family.**
