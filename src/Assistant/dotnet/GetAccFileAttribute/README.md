# Get ACC File Attribute

## Overview
Get ACC File Attribute is a .NET extension that allows you to fetch a named attribute from a file version in Autodesk Construction Cloud (ACC/BIM 360). It supports both standard file properties and custom attributes, making it useful for automation, reporting, and integration scenarios.

## Features
- Retrieve any named property (e.g., name, title, createTime, etc.) from an ACC file version.
- Retrieve custom attributes defined on ACC file versions.
- Designed for use in automation pipelines, scripts, and integrations.
- Provides clear error messages for missing or invalid input.

## How to use this Extension
1. **Input Requirements:**
   - `ProjectId`: The ACC/BIM 360 project ID.
   - `ItemId`: The file version URN or item ID.
   - `AttributeName`: The name of the attribute to fetch (e.g., `name`, `title`, or a custom attribute name).
   - `VariableName`: The variable to store the result in.
   - `HttpClient`: An authenticated HTTP client for Autodesk APIs.

2. **Usage Example:**
   - Call the extension with the required arguments. The extension will:
     - Fetch the file version metadata from ACC.
     - Search for the named property in the top-level properties.
     - If not found, search in the custom attributes array.
     - Store the result in the specified variable or return an error if not found.

## Error Handling
- Returns clear error messages if required arguments are missing or if the attribute is not found.
- Handles API and JSON parsing errors gracefully.