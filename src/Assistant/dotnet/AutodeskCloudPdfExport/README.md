# Autodesk Cloud Pdf Export Help files

## Introduction
The AutodeskCloudPdfExport Assistant Extension allows you to export your Autodesk project files to PDF format easily. This extension is designed to automate the production of PDFs from ACC and distribute to stakeholders.

## Features
- **Export to PDF**: Convert your Autodesk project files to PDF format.
- **Save to Desired Location**: Choose where you want to save the exported PDF files. The files will be saved as a zip file. If you want to export them, use the Unzip files task in COWI Assistant.

## Usage
1. **Open Assistant**: Launch the Assistant application.
2. **Install the Extension**: Select the AutodeskCloudPdfExport extension in the Assistant Extension task
3. **Configure the Extension**:
   - **Project ID**: Enter the ID of the Autodesk project you want to export.
   - **File ID**: Enter the ID of the specific file within the project.
   - **Save Path**: Specify the location where you want to save the exported PDF file.
4. **Authorize Access**: Make sure you are logged in to Autodesk in COWI Assistant.
5. **Export**: Once configured, run Assistant to export your project files to PDF format and save them to your specified location.

## Tips
Combine this with the loop task and use the variables from this to get project/file id. This will allow you to download many files without configuring this task for each file.