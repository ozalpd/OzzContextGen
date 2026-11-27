namespace OzzContextGen.Core.Models;

/// <summary>
/// A single file entry passed to <see cref="PackerEngine"/>. Carries metadata and packing
/// instructions for one source file.
/// </summary>
public record FileContextEntry
{
    /// <summary>Path relative to the scanned root directory.</summary>
    public string RelativePath { get; init; } = string.Empty;

    /// <summary>Last modified timestamp; used only as a fast-path hint and to compute <see cref="ContextStateProfile.LatestSourceWriteAt"/>.</summary>
    public DateTime LastWriteTime { get; init; }

    /// <summary>SHA-256 hex digest of the file content; the authoritative change-detection value.</summary>
    public string FileHash { get; set; } = string.Empty;

    /// <summary>File size in bytes; drives the default <see cref="PackingMode"/>.</summary>
    public long FileSize { get; init; }


    /// <summary>Optional free-text note injected into the markdown output alongside this file.</summary>
    public string ContextNote { get; set; } = string.Empty;

    /// <summary>
    /// Controls how this file is packed into the markdown output.
    /// Lazy-initialized via <see cref="GetDefaultPackingMode"/> if not explicitly set.
    /// </summary>
    public PackingMode PackingMode
    {
        get
        {
            if (_fileInclusionMode == null)
            {
                _fileInclusionMode = GetDefaultPackingMode();
            }
            return _fileInclusionMode == PackingMode.FullPack && IsBinary
                ? PackingMode.MetadataOnly
                : _fileInclusionMode.Value;
        }

        set => _fileInclusionMode = value;
    }
    PackingMode? _fileInclusionMode;

    private bool IsBinary => SourceLanguages.TryGet(Path.GetExtension(RelativePath))?.IsBinary == true;

    /// <summary>
    /// Returns <see cref="PackingMode.MetadataOnly"/> for binary and selected file types,
    /// or for files at least 32,678 bytes; otherwise returns <see cref="PackingMode.FullPack"/>.
    /// </summary>
    public PackingMode GetDefaultPackingMode()
    {
        if (IsBinary)
            return PackingMode.MetadataOnly;

        foreach (var (suffix, note) in nonFullPacks)
        {
            if (RelativePath.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(ContextNote))
                {
                    ContextNote = note;
                }
                return PackingMode.MetadataOnly;
            }
        }

        return FileSize < 32678 ? PackingMode.FullPack : PackingMode.MetadataOnly;
    }

    private static readonly (string, string)[] nonFullPacks = new (string, string)[]
    {
        (".resx", "This file contains localizable resources."),
        (".Designer.cs", "This file is auto-generated and contains designer code."),
        (".md", "This file is a markdown document and may not contain source code."),
        (".json", "This file is a JSON configuration or data file."),
        (".jsonc", "This file is a JSONC (JSON with comments) configuration or data file."),
        (".postman_collection", "This file is a Postman collection in JSON format."),
        //(".xml", "This file is an XML configuration or data file."),
        //(".config", "This file is a configuration file."),
        //(".yml", "This file is a YAML configuration or data file."),
        //(".yaml", "This file is a YAML configuration or data file."),
        //(".txt", "This file is a plain text document."),
    };
}