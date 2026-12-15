# PDF Combiner Extension

Easily merge multiple PDF files from a folder into a single PDF document.

## How to Use

### Step 1: Select Your PDFs
- Click the browse button next to **PDFs**
- Choose a folder containing PDF files, OR
- Type a path with a pattern to select specific files

### Step 2: Choose Output Location
- Click the browse button next to **Output**
- Select where to save your merged PDF and give it a name

### Step 3: Run
- Click the run button to combine all your PDFs

## 📝 Examples

| What you enter | What happens |
|---|---|
| `C:\Documents\Reports` | Combines **all** PDF files in the Reports folder |
| `C:\Documents\Invoice*.pdf` | Combines PDFs that start with "Invoice" |
| `C:\Documents\*2024*.pdf` | Combines PDFs containing "2024" in the filename |
| `C:\Documents\Report_?.pdf` | Combines files like Report_1.pdf, Report_A.pdf |

## ✅ Helpful Tips

- PDFs are combined in alphabetical order
- Only files in the selected folder are included (subfolders are not scanned)
- The `.pdf` extension will be added automatically if you forget to add it
- Output folders are created automatically if they don't exist