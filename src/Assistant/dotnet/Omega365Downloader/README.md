# Omega365 Downloader (Assistant Extension)

This extension downloads files from an Omega365 instance using the Assistant-generated UI. The UI is created from the `Omega365DownloaderArgs` class, so end users only interact with a few simple fields.

## What this extension does

- Connects to an Omega365 tenant using credentials stored in Windows Credential Manager.
- Searches a view in Omega365 using one or more simple key/value search criteria.
- Attempts to download each found file into a local folder.
- Returns a CSV-style report (semicolon-separated) with file metadata and per-file download status and error messages.

## UI fields (what you'll see)

- Application name (Password control)
	- This single field is used to look up credentials in Windows Credential Manager. The field is shown as a password input for security, but it actually identifies the stored credential entry.
	- Default value: `Omega365Downloader`.
	- The credential entry must contain the company name as the username and the API key as the password. See "Storing credentials" below.

- View name
	- The Omega365 view (table) where files are searched. This is required.

- Search criteria (key/value pairs)
	- A dictionary of column name → search value. The key autocomplete is populated from the full list of Omega365 fields (so you can pick columns like `FileName`, `Extension`, `Title`, `PrimKey`, etc.).
	- The extension will build a WHERE clause using LIKE for each value. Example: key `Title`, value `Project A` => `Title LIKE '%Project A%'`.
	- If you set a value to the literal `null` (case-insensitive), the extension will produce `Column IS NULL` for that key.
	- Multiple key/value rows are combined with `AND`.

- Download directory (folder picker)
	- Local folder where files will be saved. This is required. The extension will create the directory if it doesn't exist. Files are saved using the `FileName` value returned by Omega365 (existing files will be overwritten).

## How the search & download works (behavior notes)

- The extension calls Omega365's data API to retrieve files from the selected view. The API call includes a default filter to only return the latest non-deleted revisions (IsLatest = 1 AND Deleted IS NULL) plus the filters you provide via Search criteria.
- For each found file the extension expects a `PrimKey` (file reference) and a `FileName`. If either is missing the file won't be downloaded and an error is recorded.
- Downloads use the `FileName` as the save name and write the file into the configured folder. Existing files with the same name will be overwritten.
- The extension returns a semicolon-separated report containing these columns: Name;Id;PrimKey;FileName;FileSize;Title;FileRef;Created;Updated;Extension;Revision;Status;DownloadStatus;ErrorMessage

## Storing credentials (Windows Credential Manager)

1. Open "Credential Manager" in Windows.
2. Go to "Windows Credentials" (or "Generic Credentials" depending on Windows version).
3. Add a new Generic Credential.
	 - Internet or network address (Target): set this to the Application name you will enter in the UI (for example `Omega365Downloader` or a custom name).
	 - User name: your Omega365 company name (the subdomain used when connecting, e.g. `mycompany` for `https://mycompany.omega365.com/`).
	 - Password: your Omega365 API key.
4. In the extension UI, set the Application name field to the same Target you used above. The extension will read the credential and extract the username (company) and password (API key).

Important: The Application name field itself is shown as a password input but it is the lookup key for the credential entry.

## Example usage

Example 1 — download all PDF files with "Project X" in the title:

- Application name: `Omega365Downloader` (or the custom Target you created)
- View name: `FilesView` (replace with your actual view name)
- Search criteria:
	- Key: `Title` -> Value: `Project X`
	- Key: `Extension` -> Value: `pdf`
- Download directory: `C:\Temp\OmegaDownloads`

The extension will search the `FilesView` where Title contains `Project X` and Extension contains `pdf`, download each file, and return a report with success/failure per file.

Example 2 — find records where `ApprovalCompleted` is empty/null:

- Search criteria:
	- Key: `ApprovalCompleted` -> Value: `null`

This produces a `ApprovalCompleted IS NULL` clause in the query.

## Troubleshooting

- "CompanyName and/or API key not found." — the credential lookup failed. Make sure:
	- You created a Generic Credential with the exact Target string you enter in the Application name field.
	- The credential's username is the company name and the password is a valid API key.

- "Download directory not specified." — set a valid folder in the Download directory field.

- "View name not specified." — set the View name field.

- "No files found." — the query returned zero results. Try loosening the search criteria or verify the view name.

- Files fail to download (errors in CSV ErrorMessage column) — common causes:
	- Missing `PrimKey` or `FileName` for a record (these are required to download).
	- Network/API authentication problems (check your API key and company name).
	- File system permissions (ensure the extension has write access to the selected folder).

If you need more details, capture the returned report and inspect the `ErrorMessage` column for each row.

## Notes & limitations

- The extension constructs SQL-like WHERE clauses using simple string interpolation and LIKE clauses. Avoid entering input that contains unescaped SQL control characters if your environment has special constraints.
- The extension overwrites existing files with the same name.
- The UI presents search keys with autocomplete from a large built-in list of Omega365 fields (so you can easily select the correct column names).

## Support

If something is unclear or not working as expected, provide the following when asking for help:

1. The Application name you entered and a short description of how you stored the credential in Credential Manager.
2. The exact View name you used.
3. A screenshot or copy of the returned CSV/report (remove any sensitive data).

This README is intended for end users who will operate the Assistant-generated UI and do not need to see or edit the code.