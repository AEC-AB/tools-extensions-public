# Revision Updater

## Description

Revision Updater is a COWI Assistant extension for Autodesk Revit that monitors geometric and parameter changes to marked elements. The tool automatically tracks what was changed, when it was changed, and who changed it by maintaining detailed revision history with dates and user comments.

**Primary Purpose:** Enforce change control on locked elements and maintain a comprehensive audit trail of all modifications to elements during the design and construction phases.


## Configuration

### Action (Required)
- **Setting**: Action
- **Description**: Controls whether the Revision Updater is actively monitoring the model for changes
- **Options**:
  - **Turn on** (Register): Activates the monitoring system. The tool will track all changes to elements matching your configuration and display notifications when changes occur
  - **Turn off** (UnRegister): Deactivates the monitoring system. No notifications will be shown and no changes will be recorded
  - **Headless** (Modeless): Enables automated background monitoring without displaying pop-up dialogs. Useful for automated workflows or batch processing
- **Default**: Register
- **When to change**: Turn off monitoring temporarily if you need to make bulk edits without triggering revision notifications. Use Headless mode for automated tasks that don't require user interaction

### Status Parameter (Required, marked with *)
- **Setting**: Status Parameter
- **Description**: Specifies which element parameter controls the "locked" or "revision-controlled" status of an element
- **Expected Input**: Select from available model parameters (automatically populated from your Revit model)
- **Important Notes**:
  - This parameter must exist on the elements you want to monitor
  - Common examples: "LOD Status", "Phase", "Construction Status", "Revision Status"
  - The parameter should contain text values that match your "Required Status Values" list
- **Example**: If you have a parameter named "Construction_Status", select it here
- **Validation**: This setting is required; the extension will fail if not specified

### Required Status Values (Required)
- **Setting**: Required Status Values
- **Description**: Defines which parameter values indicate that an element is "locked" and should be monitored for changes
- **Expected Input**: List of specific values or wildcard patterns
- **Wildcard Support**: Use `*` as a wildcard to match multiple values
  - Example: `LOD3*` will match "LOD300", "LOD350", "LOD360", etc.
  - Example: `*Locked*` will match "Design Locked", "Construction Locked", etc.
  - Example: `*` (single asterisk) will match any value—all elements with this status will be monitored
- **Default**: Empty list
- **Example Usage**:
  - For phase-based tracking: "Design Phase", "Construction Phase"
  - For LOD tracking: "LOD300", "LOD350", "LOD400"
  - For status tracking: "Locked", "Under Review", "Approved"
- **Important**: Elements must have the Status Parameter set to one of these values to be included in monitoring

### Optional Status Values
- **Setting**: Optional Status Values
- **Description**: Additional status values that trigger monitoring but are treated separately from required values
- **When to Use**: Use this for tracking elements that may be under revision but are not in a locked state. Useful for tracking work-in-progress elements
- **Example**: "In Review", "Pending Approval"
- **Relationship to Required Values**: These work alongside Required Status Values—elements matching either list will be monitored

### Required Parameters to Monitor (Required)
- **Setting**: Required Parameters to Monitor
- **Description**: Specifies which element parameters will trigger a revision notification if changed. When any of these parameters change on a locked element, the user is prompted
- **Expected Input**: Select multiple parameters from your model (multi-select list box)
- **Default Behavior**: Geometric changes (location/rotation) and element deletion always trigger notifications regardless of this setting
- **Common Parameters to Monitor**:
  - Dimension-related: "Length", "Width", "Height", "Diameter"
  - Assembly parameters: "Type", "Material", "Manufacturer"
  - Project-specific: "System", "Zone", "Function"
- **Important Notes**:
  - At least one parameter must be selected; the extension will fail if this is empty
  - The more parameters you monitor, the more notifications users will see—balance thoroughness with workflow efficiency
- **Example**: For structural columns, you might monitor "Column Type", "Concrete Grade", "Reinforcement"

### Optional Parameters to Monitor
- **Setting**: Optional Parameters to Monitor
- **Description**: Additional parameters that trigger notifications if changed, but are treated as secondary monitoring points
- **When to Use**: For parameters that are nice-to-track but not critical for compliance
- **Example**: "Comments", "Notes", "Last Modified By"
- **Relationship**: These work alongside Required Parameters—changes to either list trigger notifications

### Required Comments Parameter (Required, marked with *)
- **Setting**: Comments Parameter
- **Description**: Specifies the multiline parameter where revision history and user comments are stored
- **Expected Input**: Select a multiline text parameter from your model
- **Important Notes**:
  - Must be a multiline (text) parameter, not a single-line parameter
  - This parameter stores the complete audit trail of all changes
  - Each entry includes: date, time, user initials, and the comment the user provided
- **Example Parameter Names**: "Revision History", "Comments", "Change Log", "Markup Notes"
- **Format of Stored Data**: Each revision is recorded as a new line with timestamp and user information
- **Validation**: This setting is required; the extension will fail if not specified

### Locked Date Parameter (Required, marked with *)
- **Setting**: Locked Date Parameter
- **Description**: Specifies the parameter that records the date when an element enters a locked status
- **Expected Input**: Select a date parameter from your model
- **When Updated**: Automatically populated when the element's Status Parameter is set to one of the Required or Optional Status Values
- **Use Case**: Useful for tracking when elements entered the locked phase for construction or compliance documentation
- **Example Parameter Names**: "Lock Date", "Frozen Date", "Review Start Date"
- **Validation**: This setting is required; the extension will fail if not specified

### Changed Date Parameter (Required, marked with *)
- **Setting**: Changed Date Parameter
- **Description**: Specifies the parameter that records the most recent date when a locked element was modified
- **Expected Input**: Select a date parameter from your model
- **When Updated**: Automatically updated whenever any monitored parameter changes on a locked element
- **Use Case**: Quick reference to identify which elements have been recently modified
- **Example Parameter Names**: "Last Modified Date", "Change Date", "Updated Date"
- **Validation**: This setting is required; the extension will fail if not specified
- **Note**: This is updated each time a change occurs, so it reflects the most recent modification date

### Changed Week Parameter (Optional)
- **Setting**: Changed Week Parameter
- **Description**: Optional parameter that stores the week number (or other time-period identifier) when a change last occurred
- **Expected Input**: Select a text or number parameter from your model
- **When to Use**: Useful for organizations that track changes by week number for scheduling and resource planning
- **Example**: Week "W42-2024" or "Week 42"
- **Default**: Leave empty if not needed
- **Note**: Populate this if your project requires weekly change tracking for reporting

### Default Status Value on Copied Elements
- **Setting**: Default Status Value
- **Description**: When elements are copied, this value is automatically assigned to the Status Parameter
- **Expected Input**: A value that matches one of your Required or Optional Status Values
- **When to Use**: For projects where copied elements should automatically inherit a specific status
- **Example**: If copying from "Design Phase", set this to "Design Phase" so copies maintain the same status
- **Default**: Empty (no automatic status assignment)
- **Optional Setting**: Leave blank if you want to manually set status on copied elements

### Pin Required Elements
- **Setting**: Pin Required Elements
- **Description**: Controls whether elements with a required status are automatically pinned in Revit
- **Options**:
  - **Checked (enabled)**: Elements in required status are pinned, preventing accidental moves or deletions
  - **Unchecked (disabled)**: Elements are not pinned; users can still move or delete them (notifications will still occur)
- **Default**: Checked (enabled)
- **When to Disable**: Disable pinning if your workflow requires flexible element positioning during the design phase, but you still want to track changes

### Popup Message
- **Setting**: Popup Information Message
- **Description**: Custom message displayed to users when they attempt to change a locked element
- **Expected Input**: Any text message
- **Default Message**: "Some of the changed elements is getting a revision, write what was changed!"
- **Best Practices**:
  - Keep it concise but informative
  - Example: "This element is locked for construction. Please document all changes."
  - Example: "Design is frozen. Contact the project manager before making changes."
  - Example: "Your changes will be tracked. Please provide a comment explaining the modification."
- **Use Case**: Guide users on what action is required or inform them about change tracking

### Help URL (Optional)
- **Setting**: Help URL
- **Description**: Link to external documentation or guidelines shown to users when they receive a revision notification
- **Expected Input**: A valid web URL (https://... or http://...)
- **When to Use**: Point users to detailed project guidelines, change request procedures, or approval workflows
- **Example URLs**:
  - "https://wiki.company.com/revit/change-control"
  - "https://sharepoint.company.com/projects/myproject/change-procedures"
  - "https://docs.company.com/design-phases"
- **Default**: Empty (no help link displayed)
- **Note**: Users can click this link directly from the revision notification dialog

### Status Values Display Map (Optional)
- **Setting**: Status Values and Their Description
- **Description**: Maps internal status values to user-friendly display names shown in UI buttons and reports
- **Expected Input**: Pairs of values: [Internal Value] → [Display Name]
- **Default**: Pre-populated with Norwegian design phase definitions (standard COWI workflow)
- **When to Customize**: Replace defaults with your project-specific status names
- **Example Mapping**:
  - "000" → "Early Phase"
  - "100" → "Concept Development"
  - "200" → "Design Development"
  - "400" → "Construction Docs"
  - "500" → "As-Built"
- **Use Case**: Makes status values more readable in reports and UI elements
- **Note**: You can modify this to match your organization's project phase naming

## Functionality

### How the Revision Updater Works

The Revision Updater operates in three main modes:

#### 1. **Turn On (Register Mode)**
When activated, the extension:
1. Registers a monitoring system within your Revit project
2. Scans all elements in the model matching your Status Parameter configuration
3. Identifies elements with status values in your "Required Status Values" or "Optional Status Values" lists
4. Begins tracking changes to the specified parameters on these locked elements
5. For each locked element that has no revision history yet, stores its current state as the starting point for later comparisons, so elements that were locked before the extension ran are monitored right away without setting the status again
6. For each locked element, records the lock date in your "Locked Date Parameter" if it is empty
7. Pins elements (if enabled) to prevent accidental moves or deletions
8. Displays a dialog to the user confirming activation with any configuration issues

Elements owned by another user in a workshared model are skipped when the extension is turned on. They are picked up after **Synchronize with Central** or **Reload Latest**, which repeat the check. A locked element that still has no revision history when it changes gets one at that point; that first change cannot be compared, because the state before it is unknown, and later changes are shown in the dialog as usual.

#### 2. **Turn Off (UnRegister Mode)**
When deactivated:
1. Stops all monitoring and change notifications
2. Unpins any pinned elements (if they were pinned by this extension)
3. Retains all historical data in the Comments Parameter and date fields
4. No future changes are tracked until the extension is turned on again

#### 3. **Headless Mode**
Operates without user interaction:
1. Monitors changes silently in the background
2. No pop-up notifications are displayed to users
3. All changes are still recorded in the revision history
4. Useful for automated tasks, batch processing, or server-side operations
5. Handles elements that were snoozed in normal mode

### User Workflow When Changes Occur

**When a user attempts to modify a locked element:**

1. **Notification Appears**: A dialog box displays showing:
   - The custom popup message you configured
   - The elements that were changed
   - Details about what changed (location, rotation, parameter values)
   - A text field for user comments (explaining why the change was necessary)

2. **User Action Required**: The user must:
   - Type a comment explaining the change (e.g., "Updated to match structural requirements")
   - Confirm they want to proceed with the change
   - Or cancel the change to keep the original values

3. **Change Recorded**: If confirmed:
   - The change is applied to the element
   - A new entry is added to the Comments Parameter with: date, time, user name/initials, and their comment
   - The Changed Date Parameter is updated to today's date
   - If configured, the Changed Week Parameter is updated
   - The Help URL link is provided if configured

### How to Use

#### Step 1: Prepare Your Revit Model (Prerequisites)
Before using the Revision Updater, ensure your model has all required parameters:

1. **Create Status Parameter**
   - Add a text parameter to your element family (e.g., "LOD Status", "Construction Status")
   - Apply it to all element types you want to monitor
   - Populate values on some elements to test (e.g., "LOD300", "LOD350")

2. **Create Monitoring Parameters** (optional)
   - Add text/number parameters for properties you want to track
   - Examples: "Material Type", "System", "Zone"

3. **Create Date Parameters**
   - Add date parameters for: Lock Date, Changed Date, and optionally Changed Week
   - These can be shared instance or type parameters

4. **Create Comments Parameter**
   - Add a multiline text parameter (instance parameter recommended) for revision history
   - This stores the complete audit trail

#### Step 2: Configure the Extension in Assistant

1. **Open COWI Assistant** and create a new task or edit existing one
2. **Add the Revision Updater Extension** to your task sequence
3. **Fill in all required fields** (marked with *):
   - Status Parameter: Select the parameter you created in Step 1
   - Required Status Values: Enter the values that indicate locked status (e.g., "LOD300", "LOD350")
   - Comments Parameter: Select your multiline comments parameter
   - Locked Date Parameter: Select the lock date parameter
   - Changed Date Parameter: Select the change date parameter
   - Action: Set to "Turn on" (Register)

4. **Configure optional fields**:
   - Popup Message: Write a message for your users
   - Help URL: Link to your project guidelines
   - Pin Elements: Check if you want to prevent accidental moves
   - Optional parameters: Add any additional parameters to monitor

5. **Save your Assistant task** to your project

#### Step 3: Execute and Test

1. **Run the Extension** in Assistant
2. **Observe the Confirmation Dialog**: Should show success if all parameters exist
3. **Test by Modifying an Element**:
   - In Revit, find an element with a matching status value
   - Try to change one of the monitored parameters
   - The revision notification should appear
4. **Verify Tracking**:
   - Check the Comments Parameter—it should now have an entry with your comment and timestamp
   - Check the Changed Date Parameter—it should show today's date

#### Step 4: Verify Results

1. **Element Properties**: Check a modified element to confirm:
   - Status Parameter still has the correct value
   - Comments Parameter has new entry with date/time/comment
   - Changed Date Parameter shows today's date
   - Element is pinned (if you enabled pinning)

2. **Check for Errors**: Review the Assistant execution log for any configuration errors

3. **Refine Configuration**: Adjust settings based on your testing:
   - Add more parameters to monitor if needed
   - Adjust status values if elements aren't being detected
   - Update the popup message if clarification is needed

### Visual Aids

**Note**: The following diagrams and screenshots should be added to enhance user understanding:

1. **Configuration Workflow Diagram**
   - Shows the sequence: Prepare Model → Configure Extension → Execute → Track Changes

2. **Change Notification Dialog Screenshot**
   - Illustrates what users see when they attempt to modify a locked element
   - Shows comment input field and confirmation buttons

3. **Revision History Example**
   - Sample of how audit trail appears in Comments Parameter:
     ```
     2024-12-15 14:32 - JD: Updated material to concrete grade C30
     2024-12-14 09:15 - AB: Adjusted height for structural coordination
     2024-12-13 16:45 - CM: Initial lock for construction phase
     ```

4. **Status Mapping Visual**
   - Chart showing how internal status codes map to display names

## Troubleshooting

### Issue 1: "No Revit Model is Open"
- **Causes**:
  - No Revit file is loaded when running the extension
  - Revit window is minimized or not in focus
  - Extension is running with no active document
- **Solution**:
  1. Open a Revit project file before running the extension
  2. Ensure Revit is active and focused
  3. Create a new project if needed and run the extension again
- **Resources**: COWI Assistant documentation on Revit prerequisites

### Issue 2: "Could Not Find Status Parameter"
- **Causes**:
  - The selected Status Parameter doesn't exist in the model
  - The parameter was deleted from the project
  - Wrong parameter was selected during configuration
- **Solution**:
  1. Verify the parameter exists: In Revit, go to Manage → Project Parameters and search for the parameter name
  2. If missing, create it: Add a new text parameter with the exact name/ID you configured
  3. Reload the Assistant task to refresh available parameters
  4. Re-run the extension with the correct parameter selected
- **Resources**: Revit Parameter Management guide

### Issue 3: "Status Parameter Was Not Selected" / "Comment Parameter Was Not Selected"
- **Causes**:
  - Required fields were left blank in the configuration
  - Parameter selection was cleared
  - Configuration wasn't saved properly
- **Solution**:
  1. Edit the Assistant task configuration
  2. Verify all fields marked "(required)" are populated
  3. Click into each dropdown and confirm a value is selected
  4. Save the configuration
  5. Re-run the extension
- **Resources**: Configuration section above; verify all required fields

### Issue 4: Elements Not Being Detected or Monitored
- **Causes**:
  - No elements have the exact Status Parameter values you specified
  - Status values have typos or case mismatches (e.g., "LOD300" vs "lod300")
  - Wildcard syntax is incorrect
  - Elements don't have the Status Parameter populated
- **Solution**:
  1. In Revit, use Find/Replace to search for elements with the Status Parameter
  2. Verify existing values match exactly what you entered in "Required Status Values"
  3. Check case sensitivity: "LOD300" ≠ "lod300"
  4. If using wildcards, verify syntax (e.g., "LOD3*" to match "LOD300", "LOD350")
  5. Update the Assistant configuration with correct values
  6. Re-run the extension
- **Resources**: Section "Use Wildcard in Status Values" below

### Issue 5: Changes Not Being Recorded
- **Causes**:
  - The extension is in "Turn off" mode instead of "Turn on"
  - The Comments Parameter is read-only or locked
  - The Changed Date Parameter is not properly linked
  - User cancelled the change in the notification dialog
- **Solution**:
  1. Verify Action is set to "Turn on" (Register) in the configuration
  2. In Revit, check that the Comments Parameter is editable (not read-only)
  3. Verify the Changed Date Parameter exists and is writable
  4. Confirm users are selecting "Yes/OK" in the notification dialog (not cancelling)
  5. Check the Revit log file for detailed error messages
  6. Run the extension again with corrected settings
- **Resources**: Configuration section; check Revit Event Viewer log

### Issue 6: "Element Filter Did Not Contain Any Elements"
- **Causes**:
  - No elements in the model match all your filter criteria
  - Status values don't exist in any elements
  - Status Parameter contains different values than configured
  - All matching elements were already deleted
- **Solution**:
  1. Use Revit's Schedule feature to check which elements have your Status Parameter
  2. Verify at least one element has a Status Parameter value matching your configuration
  3. Add a few test elements with the required status values
  4. Check for leading/trailing spaces in status values (e.g., "LOD300 " has a space)
  5. Use wildcards if exact matches aren't working: "LOD*" to catch any LOD status
  6. Re-run the extension
- **Resources**: Revit Scheduling guide; wildcard usage section below

### Issue 7: Elements Keep Getting Unpinned or Status Gets Reset
- **Causes**:
  - Multiple monitoring tasks are running simultaneously
  - The Default Status Value is overwriting your intended values
  - Another process is modifying the same elements
  - Revit is synchronizing changes in a workshared model
- **Solution**:
  1. Run only one Revision Updater task at a time
  2. Check the Default Status Value setting—ensure it matches your intended value
  3. Verify no other macros or extensions are modifying the same parameters
  4. If using workshare, have one user run the extension at a time
  5. Check the Assistant execution log for conflicts
- **Resources**: COWI Assistant workshare guidance

### Issue 8: Performance Degradation / Model Becomes Slow
- **Causes**:
  - Too many parameters being monitored (excessive event triggers)
  - Very large model with thousands of locked elements
  - Inefficient Status Parameter queries
  - Memory buildup from many change events
- **Solution**:
  1. Reduce the number of parameters in "Required Parameters to Monitor"—keep only critical ones
  2. Split large projects into zones or phases if possible
  3. Run the extension during off-hours if monitoring large models
  4. Close and reopen the Revit file periodically to refresh memory
  5. Contact COWI support if performance doesn't improve
- **Resources**: Revit performance optimization guide

## FAQ

- **Q: What happens if I turn off the Revision Updater mid-project?**
  - **A:** All existing revision history data (dates and comments) is preserved. When you turn it back on, it will resume monitoring. Elements that were pinned will be unpinned, and no new changes will be recorded while it's off.

- **Q: Can I monitor changes to nested families or sub-components?**
  - **A:** The extension monitors top-level elements (walls, doors, floors, generic models, etc.). For nested components, ensure the parameters are promoted to the host element level where the extension can access them.

- **Q: What if multiple users edit the same element simultaneously?**
  - **A:** In workshared models, only the last user to save wins. All changes from all users are recorded chronologically in the Comments Parameter, so you'll have a complete audit trail of who changed what and when.

- **Q: Can I use this on shared coordinates or linked models?**
  - **A:** The extension monitors elements within the active document only. For linked models, you would need to run the extension on each linked file separately.

- **Q: What date/time format is used in the revision history?**
  - **A:** Standard ISO format (YYYY-MM-DD HH:MM) followed by user initials. Example: "2024-12-15 14:32 - JD: Updated material".

- **Q: How many elements can the Revision Updater handle?**
  - **A:** Performance depends on model size and hardware, but the tool can monitor thousands of elements. For models with 10,000+ locked elements, test performance in off-hours first.

- **Q: Can I export the revision history from the Comments Parameter?**
  - **A:** Yes. Use Revit's Schedule functionality to export the Comments Parameter to Excel, or use Assistant's reporting features if available.

- **Q: What happens if the Status Parameter is deleted after the extension is active?**
  - **A:** The extension will stop detecting locked elements and will report a configuration error the next time you try to run it. You'll need to recreate the parameter or update the configuration.

- **Q: Can I have different monitoring configurations for different element types?**
  - **A:** Not with a single task. If you need different settings for walls vs. doors, you would create separate Assistant tasks with different Status Parameters or filter criteria.

- **Q: Is there a limit to comment length?**
  - **A:** Comments are stored in multiline text parameters, which typically support up to 65,000 characters. Very long revision histories may impact performance; consider archiving old entries periodically.

## Use Cases

### Use Case 1: Construction Phase Change Control
**Scenario:** Your project has moved to construction phase and all structural elements are locked. You need to track any changes and who made them.

**Setup:**
1. Create a "Lock_Status" parameter with value "Construction_Phase"
2. Apply to all structural elements and set their status to "Construction_Phase"
3. Configure Revision Updater with:
   - Status Parameter: Lock_Status
   - Required Status Values: Construction_Phase
   - Comments Parameter: Construction_Changes
   - Changed Date Parameter: Last_Change_Date
4. Run the extension set to "Turn on"

**Workflow:**
- When a structural element is modified, users see the notification
- They must explain why (e.g., "Adapted to MEP routing")
- The change is recorded with their name, time, and comment
- Project manager can review changes daily using the Comments Parameter

### Use Case 2: LOD-Based Tracking Through Design Phases
**Scenario:** You want to track which elements have been fully designed (LOD 400) and prevent accidental changes to finished work.

**Setup:**
1. Create "LOD_Status" parameter with values: LOD 200, LOD 300, LOD 350, LOD 400
2. Configure Revision Updater with:
   - Status Parameter: LOD_Status
   - Required Status Values: LOD 400 (only finished elements)
   - Optional Status Values: LOD 350 (work-in-progress)
   - Parameters to Monitor: Type, Material, Dimensions
3. Set Pin Elements: Yes (to prevent accidental deletion)

**Workflow:**
- Elements at LOD 400 are pinned and tracked
- Any changes trigger a notification requiring justification
- Change log shows design evolution through the project

### Use Case 3: Automated Change Tracking with Headless Mode
**Scenario:** You run automated MEP coordination in Assistant using scripts/plugins. You want to track all changes made during this process without pop-ups.

**Setup:**
1. Create a task sequence with multiple extension operations
2. Add Revision Updater in "Headless" mode (no pop-ups)
3. Configure to monitor relevant parameters

**Workflow:**
- Automated tools make changes silently
- All changes are still recorded in revision history
- Later, in normal mode, users see the complete log of what was automated
- Project managers can audit the automated changes

### Use Case 4: Design Freeze Documentation
**Scenario:** At design freeze, you lock all architectural elements and need proof that nothing changed after approval.

**Setup:**
1. Create "Design_Freeze_Status" parameter
2. Mark approved elements with "Frozen"
3. Configure Revision Updater with wildcard: "Frozen*" to catch variations
4. Enable Help URL pointing to change request procedure
5. Set Pin Elements: Yes

**Workflow:**
- Any change attempt shows the notification with change request URL
- All attempted changes (successful or cancelled) are logged
- Provides regulatory compliance documentation

## Supported Features

### Wildcard Support in Status Values
The Revision Updater supports wildcard patterns for flexible status matching:

- **Single Wildcard**: `LOD3*` matches LOD300, LOD350, LOD360, LOD400
- **Multi-character Wildcard**: `*Locked*` matches Design_Locked, Phase_Locked, Temporarily_Locked
- **Universal Match**: `*` (single asterisk) matches any value—all elements with the Status Parameter will be monitored
- **Case Sensitive**: `LOD3*` will NOT match `lod3*`

### Multiline Comments with Automatic Formatting
When users add comments, they're automatically formatted with:
- Date (YYYY-MM-DD format)
- Time (HH:MM format)
- User name/initials
- User's comment text

Example stored entry:
```
2024-12-15 14:32 - JD: Updated material to concrete grade C30
```

### Geometric Change Detection
In addition to parameter monitoring, the extension detects:
- Element position changes (moves)
- Element rotation changes
- Element deletion attempts
- Changes to dependent parameters

### Element Pinning
When enabled, locked elements are pinned in Revit, preventing:
- Accidental moves or rotations
- Accidental deletion
- Placement at incorrect coordinates

Pinned elements still allow parameter editing (which is tracked).

### Status-Based Element Filtering
Elements are automatically filtered based on:
1. Presence of the Status Parameter
2. Status Parameter value matching your list
3. Element type compatibility

## Limitations and Known Issues

### Known Limitations

1. **Single Document**: The extension operates only on the active document. Linked models must be processed separately.

2. **Parameter Scope**: Only monitors parameters that exist on the element level. Shared parameters across families work, but global Revit properties are not monitored.

3. **Workshare Limitations**: In workshared models, only one user should run the extension at a time to avoid conflicts.

4. **Element Type Changes**: If an element's type is changed, it may lose parameter values and escape monitoring.

5. **Large Model Performance**: Models with 20,000+ monitored elements may experience performance degradation.

6. **Comments Parameter Size**: Very long revision histories (100+ entries) may impact UI performance when displaying the parameter.

7. **View-Specific**: The extension works globally on elements regardless of view visibility. Hidden elements are still monitored.

8. **Insulation Position**: Revit does not update the location of pipe and duct insulation when its host moves, so a moved insulation is not reported on its own. Moves are recorded on the host pipe or duct when it is locked; changes to insulation parameters and thickness are still detected.

### Known Issues

- In rare cases with very large comments fields, Revit may take longer to save the file
- If Revit crashes before saving, the most recent changes may not be recorded
- Pinned elements unpinned manually by users are not re-pinned automatically

## Support

For assistance or to report issues:

- **COWI Assistant Support**: Contact your COWI implementation team or project manager
- **Issue Tracking**: Report bugs or feature requests to the COWI Tools team
- **Community Resources**: Check the COWI Assistant wiki or internal documentation portal
- **Email Support**: support@cowi.com or your dedicated project support contact

## Version History

- **Version 0.2.5 - December 2026**
  - Fixed "SyncHandler already initialized" when a model is reopened
  - The Changed week parameter is now optional, and required and optional settings are marked in the UI
  - Elements that already have a locked status are monitored as soon as the extension is turned on, and again after Synchronize with Central and Reload Latest
  - A locked element without revision history gets one the first time it changes, instead of the change being ignored
  - Elements without a location point or curve (for example duct insulation) can now be monitored
  - Fixed the change dialog failing for elements without a level

- **Version 0.2.4 - October 2026**
  - Added support for Revit 2027 using .NET 10

- **Version 0.2.3 - December 2025**
  - Added support for Revit 2025 and 2026

- **Version 0.2.1 - October 2024**
  - Added optional "Changed Week Parameter" for weekly tracking
  - Improved wildcard matching logic
  - Bug fixes for element filtering

- **Version 0.2.0 - August 2024**
  - Initial public release
  - Core monitoring functionality
  - Comments and date tracking
  - Element pinning support
  - Headless mode for automation

---

*This documentation is designed for engineers and architects implementing change control workflows in Revit. For developers extending this tool, see the code documentation and developer guide.*
