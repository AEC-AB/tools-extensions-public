# Duplicate Parameter Value Cleaner Help Files

## How to use this Extension

The Duplicate Parameter Value Cleaner is a Revit extension for COWI Assistant that identifies and manages duplicate parameter values across selected elements in your Revit model. It allows you to maintain data integrity by ensuring unique parameter values, with options to automatically reset duplicates based on customizable priorities.

## Configuration Options

- **Elements**: Select which elements to check for duplicate values. You can configure filters to select elements by view, by selection, or by specific criteria including category and parameter values.

- **Parameter Name**: The parameter to check for duplicate values. Must be a shared parameter or project parameter.

- **Case Sensitive**: When enabled, parameter values will be compared with case sensitivity (e.g., "ABC" and "abc" would be considered different values).

- **Reset Duplicates**: When enabled, duplicate parameter values will be reset according to your prioritization rules.

- **Reset to Value**: The value that will be applied to duplicate elements. This should be a string for text parameters or a number for numerical parameters.

- **Fail on Warnings**: When enabled, the task will be marked as failed if duplicate values are found, which can trigger notifications or email alerts.

- **Priority Sorting**: Choose how to determine which element keeps its original value:
  - **By Element ID**: Elements with the lowest Element ID will keep their value
  - **By Parameter Value**: Elements will be prioritized based on values in a specified parameter

- **Priority Parameter**: The parameter used to determine priority when using "By Parameter Value" sorting.

- **Priority Sorting List**: Define the order of priority values. The element with the highest priority value (first in the list) will keep its original value.

- **Prevent Reset Parameter**: Specify a parameter that can exempt elements from being reset.

- **Prevent Reset Values**: List of values for the prevent reset parameter that will exempt elements from being reset.

## How It Works

1. The extension scans all selected elements for the specified parameter.
2. It identifies groups of elements that share the same parameter value.
3. Within each group of duplicates:
   - One element keeps its original value (based on your priority settings)
   - All other elements have their parameter value reset to your specified value
   - Elements with exemption values are skipped

## Example Workflow

1. **Identify a Problem**: You notice that multiple elements have the same mark value, which should be unique.
2. **Configure the Extension**:
   - Select elements to check (e.g., all structural framing elements)
   - Set "Parameter Name" to "Mark"
   - Enable "Reset Duplicates"
   - Set "Reset to Value" to an empty string or default value
   - Choose "By Parameter Value" for sorting
   - Set "Priority Parameter" to "Phase Created"
   - Add priority values like ["New Construction", "Existing", "Demo"]

3. **Run the Extension**: The extension will find all duplicate mark values and reset all but one in each duplicate group.
4. **Results**: The highest priority element in each duplicate group (e.g., elements in "New Construction" phase) will keep its original mark value.

## Troubleshooting

### No Elements Selected

- **Causes**: Filter configuration may be too restrictive.
- **Solution**: Verify your element selection filter captures the intended elements.

### Parameter Values Not Resetting

- **Causes**:
  - The parameter might be read-only or formula-driven
  - Elements might be protected by the "Prevent Reset" settings
  - The reset value might be incompatible with the parameter type

- **Solution**:
  - Check that the parameter can be modified
  - Review your "Prevent Reset" configuration
  - Ensure your reset value is compatible (number for number parameters, text for text parameters)

## Frequently Asked Questions

- **Q: Can I use this with family parameters?**
  - **A: No, this extension only works with shared parameters and project parameters on model elements.**

- **Q: What happens if all elements in a duplicate group are protected by "Prevent Reset"?**
  - **A: If all elements are protected, none will be reset, and the duplicate values will remain.**

- **Q: Can I use this extension in workshared models?**
  - **A: Yes, but ensure you have permission to modify the elements you're checking.**

- **Q: How does the priority sorting work?**
  - **A: For "By Element ID", the element with the lowest ID (typically the first created) keeps its value. For "By Parameter Value", the extension uses your prioritized list of values, keeping the value for the element with the highest priority.**