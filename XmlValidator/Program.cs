using System.Xml;
using System.Xml.Schema;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;

string xmlFilePath = @"c:/salvari/order.xml";
string xsdFilePath = @"c:/salvari/order.xsd";

XmlValidator validator = new XmlValidator();
validator.ValidateXml(xmlFilePath, xsdFilePath);

public class XmlValidator
{
    private bool isValid = true;
    private readonly Stack<string> _elementStack = new();
    private string CurrentPath => "/" + string.Join('/', _elementStack.Reverse());

    private int? _firstErrorLine;
    private int? _firstErrorPos;

    public void ValidateXml(string xmlFilePath, string xsdFilePath)
    {
        XmlReaderSettings settings = new XmlReaderSettings
        {
            ValidationType = ValidationType.Schema
        };
        settings.ValidationFlags |= XmlSchemaValidationFlags.ReportValidationWarnings;
        settings.ValidationEventHandler += new ValidationEventHandler(ValidationCallback);
        settings.Schemas.Add(null, xsdFilePath);

        using (XmlReader reader = XmlReader.Create(xmlFilePath, settings))
        {
            while (reader.Read())
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element:
                        _elementStack.Push(reader.Name);
                        if (reader.IsEmptyElement)
                        {
                            _elementStack.Pop();
                        }
                        break;
                    case XmlNodeType.EndElement:
                        if (_elementStack.Count > 0)
                            _elementStack.Pop();
                        break;
                }
            }
        }

        Console.WriteLine(isValid ? "XML document is valid." : "XML document is not valid.");

        if (!isValid && _firstErrorLine is not null)
        {
            Console.WriteLine($"Opening Notepad at first error line: {_firstErrorLine}");
            TryOpenNotepadAtLine(xmlFilePath, _firstErrorLine.Value);
        }
    }

    private void ValidationCallback(object? sender, ValidationEventArgs e)
    {
        var schemaEx = e.Exception as XmlSchemaException;
        string path = CurrentPath;
        string lineInfo = schemaEx is not null && schemaEx.LineNumber > 0
            ? $" (line {schemaEx.LineNumber}, pos {schemaEx.LinePosition})"
            : string.Empty;

        if (e.Severity == XmlSeverityType.Error)
        {
            Console.WriteLine($"Validation Error: {e.Message} Path: {path}{lineInfo}");
            if (_firstErrorLine is null && schemaEx is not null && schemaEx.LineNumber > 0)
            {
                _firstErrorLine = schemaEx.LineNumber;
                _firstErrorPos = schemaEx.LinePosition;
            }
            isValid = false;
        }
        else
        {
            Console.WriteLine($"Validation Warning: {e.Message} Path: {path}{lineInfo}");
        }
    }

    private void TryOpenNotepadAtLine(string filePath, int lineNumber)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("Notepad navigation only implemented for Windows.");
            return;
        }
        try
        {
            Process p = Process.Start(new ProcessStartInfo
            {
                FileName = "notepad.exe",
                ArgumentList = { filePath },
                UseShellExecute = true
            })!;

            // Wait for main window
            for (int i = 0; i < 100; i++)
            {
                if (p.HasExited) return;
                if (p.MainWindowHandle != IntPtr.Zero) break;
                Thread.Sleep(50);
            }
            if (p.MainWindowHandle == IntPtr.Zero)
            {
                Console.WriteLine("Could not get Notepad window handle.");
                return;
            }

            // Find the edit control
            IntPtr editHwnd = FindWindowEx(p.MainWindowHandle, IntPtr.Zero, "Edit", null);
            if (editHwnd == IntPtr.Zero)
            {
                Console.WriteLine("Could not find edit control in Notepad.");
                return;
            }

            // Convert 1-based lineNumber to 0-based for EM_LINEINDEX
            int targetLineZeroBased = Math.Max(0, lineNumber - 1);

            // Get character index of start of the line
            IntPtr charIndexPtr = SendMessage(editHwnd, EM_LINEINDEX, (IntPtr)targetLineZeroBased, IntPtr.Zero);
            int charIndex = charIndexPtr.ToInt32();
            if (charIndex < 0)
            {
                Console.WriteLine("Failed to resolve line in Notepad (maybe file shorter than expected).");
                return;
            }

            // Place caret: select zero-length range at that char
            SendMessage(editHwnd, EM_SETSEL, (IntPtr)charIndex, (IntPtr)charIndex);
            // Scroll caret into view
            SendMessage(editHwnd, EM_SCROLLCARET, IntPtr.Zero, IntPtr.Zero);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to open Notepad at line: {ex.Message}");
        }
    }

    // Win32 interop
    [DllImport("user32.dll", SetLastError = false, CharSet = CharSet.Auto)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

    private const int EM_LINEINDEX = 0x00BB;
    private const int EM_SETSEL = 0x00B1;
    private const int EM_SCROLLCARET = 0x00B7;
}