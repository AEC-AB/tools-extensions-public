# Electrical System Connection

The Electrical System Connection utility simplifies the process of connecting electrical systems to panels in Autodesk Revit. This guide provides an overview of the tool, explains how to configure it, and outlines its usage.

## Overview

Connecting electrical systems in Revit can be complex, but Electrical System Connection streamlines the process. This tool enables you to preconfigure rules for connections, specify the number of connections per circuit and panel, and customize the handling of existing connections. This makes the process more efficient and less prone to errors.

## Configuration

Before using Electrical System Connection, you need to configure its settings. Here are the key configuration options:

1. **Connectors per Circuit**: Specify the maximum number of connectors per circuit. Use '0' for unlimited connectors per circuit.

2. **Panel Option**: Choose how to select the panel for circuit connections. Options include:
   - **Select Panel**: Manually select the panel during the process.
   - **Use Existing System**: Automatically use the existing system in the panel.

3. **Connectors per Panel**: Define the maximum number of connectors per panel. Use '0' for unlimited connectors per panel.

4. **Electrical System Type**: Select the type of electrical system to connect.

5. **Connection Option**: Choose how to handle reconnecting connectors. Options include:
   - **Include in Existing System**: Add connectors to the existing system.
   - **Exclude from Existing System**: Do not add connectors to the existing system.
   - **Create New System**: Create a new electrical system.

6. **Building Phase with Spaces**: Specify the phase to get spaces from.

7. **Name Contains**: Restrict the selection to elements with specific names.

8. **Voltage**: Specify the voltage to filter elements. Leave blank if not used for filtering.

9. **Electrical Phases**: Specify the number of phases for filtering elements. Leave blank if not used for filtering.

10. **Connector Description**: Filter elements by connector description.

11. **Element Parameter Filters**: Specify element parameter filters. Define a list of parameter names and values.

12. **Panel to Place**: Specify the name of the panel to place (applicable if the panel option is 'Place Panel').

13. **Default Height**: Set the default panel height for placed panels.

14. **Add Index to Elements**: Choose how to add an index to elements:
    - **By Circuit Order**: Add an index based on the element's position in the circuit.
    - **Combine Circuit Numbers**: Combine all circuit numbers on the element as an index.

15. **Index Parameter Name**: Specify the name of the parameter to store the index.

16. **Index Format**: Define the format of the index.

17. **Index Separator**: Set the separator between multiple indexes.
