namespace SmartDesktop.Core.Tests;

/// <summary>
/// 每个测试用例独占的临时目录，测试结束后递归删除。
/// </summary>
internal sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Root = Path.Combine(Path.GetTempPath(), "smartdesktop-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    /// <summary>临时目录根路径。</summary>
    public string Root { get; }

    /// <summary>拼接临时目录内的路径。</summary>
    public string Combine(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>读取临时目录内文件的全部文本。</summary>
    public string ReadAllText(params string[] parts) => File.ReadAllText(Combine(parts));

    /// <summary>向临时目录写文本文件（UTF-8 无 BOM）。</summary>
    public string WriteAllText(string fileName, string content)
    {
        string path = Combine(fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new System.Text.UTF8Encoding(false));
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // 测试断言已经跑完，清理失败不影响结论。
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
