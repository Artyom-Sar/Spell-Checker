using SpellChecker.Core;

// Usage: SpellChecker.Cli [inputFile] [outputFile]
// Either argument may be omitted, or given as "-", to use standard input/output, so the program
// can be driven either by file paths or by shell redirection.

TextReader? fileInput = null;
TextWriter? fileOutput = null;

try
{
    if (args.Length >= 1 && args[0] != "-")
    {
        fileInput = new StreamReader(args[0]);
    }

    if (args.Length >= 2 && args[1] != "-")
    {
        fileOutput = new StreamWriter(args[1]);
    }

    TextReader input = fileInput ?? Console.In;
    TextWriter output = fileOutput ?? Console.Out;

    new SpellCheckDocumentProcessor().Process(input, output);
    output.Flush();
    return 0;
}
catch (Exception ex) when (ex is IOException
                              or UnauthorizedAccessException
                              or ArgumentException
                              or NotSupportedException
                              or System.Security.SecurityException)
{
    // Covers a missing or unreadable input file, an unwritable output path, and malformed path
    // arguments. Anything else is a genuine defect and is left to propagate.
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 1;
}
finally
{
    fileInput?.Dispose();
    fileOutput?.Dispose();
}
