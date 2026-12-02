using OptimizerPro.Core.Infrastructure;
using Xunit;

namespace OptimizerPro.Core.Tests;

public sealed class SafetyTests
{
    private static string TempFolder()
    {
        var path = Path.Combine(Path.GetTempPath(), "optimizerpro-tests", Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(path);
        return path;
    }

    [Fact]
    public void Rejects_paths_outside_allowed_roots()
    {
        var home = AppPaths.UserProfile;
        Assert.False(SafePath.IsDeletable(Path.Combine(home, "important.txt"), out var reason));
        Assert.NotNull(reason);
    }

    [Fact]
    public void Rejects_personal_folders_even_inside_an_allowed_root()
    {
        // A folder named like a personal folder must be refused even when it sits inside
        // a root this application is otherwise allowed to clean.
        var root = TempFolder();
        var documents = Path.Combine(root, "Documents");
        Directory.CreateDirectory(documents);
        var file = Path.Combine(documents, "letter.docx");
        File.WriteAllText(file, "keep me");

        try
        {
            Assert.False(SafePath.IsDeletable(file, out var reason));
            Assert.NotNull(reason);
            Assert.False(SafePath.IsDeletable(documents, out _));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Accepts_a_file_inside_the_temp_folder()
    {
        var folder = TempFolder();
        var file = Path.Combine(folder, "leftover.tmp");
        File.WriteAllText(file, "disposable");

        try
        {
            Assert.True(SafePath.IsDeletable(file, out var reason), reason);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Rejects_a_symbolic_link()
    {
        var folder = TempFolder();
        var target = TempFolder();
        var file = Path.Combine(target, "data.bin");
        File.WriteAllText(file, "real data");
        var link = Path.Combine(folder, "link.bin");

        try
        {
            File.CreateSymbolicLink(link, file);
        }
        catch (Exception)
        {
            // Creating links is not permitted in every environment; nothing to assert then.
            Directory.Delete(folder, true);
            Directory.Delete(target, true);
            return;
        }

        try
        {
            Assert.False(SafePath.IsDeletable(link, out _));
            Assert.True(File.Exists(file));
        }
        finally
        {
            Directory.Delete(folder, true);
            Directory.Delete(target, true);
        }
    }

    [Fact]
    public void Rejects_a_drive_root()
    {
        Assert.False(SafePath.IsDeletable(Path.GetPathRoot(Path.GetTempPath())!, out _));
    }
}
