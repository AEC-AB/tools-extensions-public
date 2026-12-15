# dRofus Delete Unused Occurrences

## Description

dRofus Delete Unused Occurrences is an assistant extension designed to help users efficiently delete unused occurrences in their dRofus database. This tool streamlines the process of identifying and removing redundant data, improving database performance and organization.

The extension checks which occurrences exist in the dRofus database but not in the Revit model. Depending on their status, these unused occurrences will either be deleted or archived:

- Items with locked statuses (configurable, defaults to "F3", "F4", "F5") will be archived with the archive status
- Items with wait status (configurable, defaults to "F2") will be kept but flagged
- Items with no status or statuses not in the locked list will be deleted

## Workflow

This extension works together with the **dRofusGetOccurenceIds** Revit extension:

1. First, run the **dRofusGetOccurenceIds** extension in Revit to collect all dRofus occurrence IDs from the current model
2. Then, run this extension (**dRofus Delete Unused Occurrences**) to identify and process occurrences that exist in dRofus but not in the Revit model

The **dRofusGetOccurenceIds** extension collects:
- The model name from the Revit project information parameter `model_name_drofus`
- All dRofus occurrence IDs from elements with the specified parameter
- This data is passed as variables to the dRofus Delete Unused Occurrences extension

## Setting Up an Assistant Task

To use these extensions effectively, you need to set up an Assistant task that runs both extensions in sequence:

1. In Assistant, create a new Extension Task.
2. Add both extensions to the task in the following order:
   - First: **dRofusGetOccurenceIds** (Revit extension)
   - Second: **dRofus Delete Unused Occurrences** (Assistant extension)

3. Configure the **dRofusGetOccurenceIds** extension:
   - Select the shared parameter that contains the dRofus occurrence IDs in your Revit model

4. Configure the **dRofus Delete Unused Occurrences** extension with all required settings (see Configuration section below).

5. Save the task with an appropriate name like "Clean dRofus Occurrences".

When you run this task, Assistant will:
1. First execute the dRofusGetOccurenceIds extension in Revit to collect all occurrence IDs
2. Pass those IDs as variables to the dRofus Delete Unused Occurrences extension
3. Process the unused occurrences based on your configuration

## Requirements

- Your Revit model must have a `model_name_drofus` parameter in the Project Information
- Elements in your Revit model must have a shared parameter containing dRofus occurrence IDs
- Both extensions must be installed in your Assistant environment

## Configuration

- **Login to dRofus**: Specify the dRofus server to connect to. Defaults to `db2.nosyko.no`.
- **Database**: The dRofus database to connect to. This is a required field.
- **Project Id**: The dRofus project ID to connect to. Defaults to `01`.
- **dRofus Status Field**: The dRofus status field to use. This is a dropdown selection that will be populated with available status fields.
- **dRofus Model Name Field**: The dRofus model name field to use. This is a dropdown selection that will be populated with available model name fields.
- **Locked statuses**: A list of statuses that are locked and should not be deleted. Defaults to `["F3", "F4", "F5"]` but can be customized to match your project's workflow.
- **Wait status**: The status for elements that are not locked yet but are waiting. Defaults to `"F2"` but can be customized.
- **Archive status**: The status to be set on elements that should be archived. Defaults to `"F6"` but can be customized.
- **Failed delete status**: Optional. When dRofus refuses to delete an occurrence (403 Forbidden), the occurrence is skipped and this status is set on it instead, so it can be found and handled later. Leave empty to leave those occurrences unchanged. If the status can't be set either, the result says so for that occurrence.
- **Action to perform**:
  - **DryRun**: Just check the status (don't delete or archive). Use this to review what changes would be made before actually performing them.
  - **Run**: Delete and archive items in dRofus based on their status.
- **Report Path**: The path to save the report of unused occurrences. If not specified, no report will be generated.

## Functionality

- **Description**: This extension scans the dRofus database for unused occurrences and provides an option to delete them. It ensures that only redundant data is removed, preserving the integrity of the database. The extension processes items differently depending on their status:
  - Items found in the Revit model are skipped.
  - Items not found in the Revit model:
    - If they have no status or an empty status, they will be deleted.
    - If they already have the archive status, they will be skipped.
    - If they have the wait status, they will be flagged but not changed.
    - If they have a locked status, they will be archived with the archive status instead of being deleted.
    - If they have any other status, they will be deleted.

- **How to Use**:
  1. Install both extensions (dRofusGetOccurenceIds and dRofus Delete Unused Occurrences).
  2. Create an Assistant task with both extensions in the correct order (as described in "Setting Up an Assistant Task").
  3. Open your Revit model.
  4. Run the task in Assistant.
  5. The first time you run the task, use DryRun mode to get a report of what will be changed.
  6. Review the list of unused occurrences.
  7. When you're confident with the changes, switch to Run mode and run the task again to apply the changes.

## Action Types Explained

### DryRun Mode
In DryRun mode, the extension will:
- Identify all occurrences that are in the dRofus database but not in the Revit model
- Categorize them based on their status
- Generate a report showing what would happen to each occurrence if you ran in Run mode
- No actual changes are made to your database

### Run Mode
In Run mode, the extension will:
- Perform the same identification and categorization as DryRun mode
- Delete occurrences that have no status or a non-locked status
- Archive occurrences that have a locked status by changing their status to the archive status
- Generate a report of all changes made

## Troubleshooting

### Issue 1: Unable to connect to the database

- **Causes**: Incorrect database connection settings or network issues.
- **Solution**: Verify the connection details and ensure network connectivity.

### Issue 2: Deletion process fails

- **Causes**: Insufficient permissions or database constraints.
- **Solution**: Ensure the user has the necessary permissions and check for database constraints. Occurrences refused with 403 Forbidden are skipped and listed in the result, and the run is reported as Partially succeeded. Set **Failed delete status** to mark them in dRofus.

### Issue 3: "No elements selected" or "Model name not set" error

- **Causes**: The dRofusGetOccurenceIds extension was not run first, or it didn't find any occurrences.
- **Solution**:
  - Make sure you've set up an Assistant task with both extensions in the correct order.
  - Verify that your Revit model has the `model_name_drofus` parameter in the Project Information.
  - Verify that your Revit model has elements with the specified dRofus occurrence ID parameter.
  - Check that at least 4 elements have valid dRofus occurrence IDs (this is the minimum required).

### Issue 4: "Failed to get model name" error

- **Causes**: The model_name_drofus parameter is missing or empty in your Revit model.
- **Solution**: Add the parameter to your Project Information and set a valid model name that matches your dRofus model.

## FAQ

- **Q: Can I undo a deletion?**
  - **A: No, deletions are permanent. Ensure you review the list carefully before confirming, and always run in DryRun mode first.**

- **Q: Does this extension support batch processing?**
  - **A: Yes, it can process multiple occurrences in a single operation.**

- **Q: Can I customize the status codes used by the extension?**
  - **A: Yes, all status codes (locked, wait, archive) can be customized in the configuration to match your project's workflow.**

- **Q: How does the extension know which occurrences exist in my Revit model?**
  - **A: It relies on the dRofusGetOccurenceIds extension to collect this information from your active Revit model.**

- **Q: Do I need to run the dRofusGetOccurenceIds extension manually before running this extension?**
  - **A: No, not if you set up an Assistant task with both extensions. The task will automatically run them in the correct sequence.**

- **Q: What is the minimum number of elements required for this extension to work?**
  - **A: The extension requires at least 4 elements with valid dRofus occurrence IDs to be present in your Revit model.**
