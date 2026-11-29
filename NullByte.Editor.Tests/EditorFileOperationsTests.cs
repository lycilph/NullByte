using System.Text;
using NullByte.Editor.Tests.Infrastructure;
using static NullByte.Editor.Tests.Infrastructure.EditorResponse;

namespace NullByte.Editor.Tests;

/// <summary>The file operations of the editor protocol: stat, read, write, create, delete and rename.</summary>
public sealed class EditorFileOperationsTests
{
    // ---- reading ----

    [Fact]
    public async Task Stat_describes_nested_files_and_directories()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "tools/net/scan.cx", "héllo");   // 6 bytes in UTF-8

        var file = (await editor.SendAsync("stat", "/home/tools/net/scan.cx"))["result"]!;
        Assert.Equal("file", file["type"]!.GetValue<string>());
        Assert.Equal(6, file["size"]!.GetValue<long>());
        Assert.True(file["created"]!.GetValue<long>() > 0);
        Assert.True(file["modified"]!.GetValue<long>() > 0);

        Assert.Equal("directory", (await editor.SendAsync("stat", "/home/tools/net"))["result"]!["type"]!.GetValue<string>());
        Assert.Equal("directory", (await editor.SendAsync("stat", "/home"))["result"]!["type"]!.GetValue<string>());
        Assert.Equal("NotFound", Code(await editor.SendAsync("stat", "/home/tools/nope")));
    }

    [Fact]
    public async Task ReadDirectory_lists_the_direct_children_with_their_kinds()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "z.cx", "x");
        editor.Files.WriteFile("home", "tools/net/scan.cx", "x");
        editor.Files.CreateDirectory("home", "empty");

        Assert.Equal(new[] { "empty:directory", "tools:directory", "z.cx:file" },
            Entries(await editor.SendAsync("readDirectory", "/home")));
        Assert.Equal(new[] { "net:directory" }, Entries(await editor.SendAsync("readDirectory", "/home/tools")));
        Assert.Equal("NotADirectory", Code(await editor.SendAsync("readDirectory", "/home/z.cx")));
        Assert.Equal("NotFound", Code(await editor.SendAsync("readDirectory", "/home/nope")));
    }

    [Fact]
    public async Task ReadFile_reads_nested_files_and_refuses_directories()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "tools/a.cx", "hello");

        var response = await editor.SendAsync("readFile", "/home/tools/a.cx");

        Assert.Equal("hello", response["result"]!["content"]!.GetValue<string>());
        Assert.Equal("IsADirectory", Code(await editor.SendAsync("readFile", "/home/tools")));
        Assert.Equal("NotFound", Code(await editor.SendAsync("readFile", "/home/tools/nope.cx")));
    }

    // ---- writing and creating ----

    [Fact]
    public async Task WriteFile_creates_the_file_and_its_directories()
    {
        var editor = EditorTestSetup.CreateHarness();

        var response = await editor.SendAsync("writeFile", "/home/tools/net/scan.cx",
            ("content", "x"), ("create", true), ("overwrite", false));

        Assert.Null(Code(response));
        Assert.True(response["result"]!["created"]!.GetValue<bool>());
        Assert.Equal(new[] { "tools", "tools/net" }, editor.Files.ListDirectories("home"));
        Assert.Equal(new[] { "tools/net/scan.cx" }, editor.Files.ListFiles("home"));
    }

    [Fact]
    public async Task WriteFile_explains_what_is_in_the_way()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.CreateDirectory("home", "dir");
        editor.Files.WriteFile("home", "a.cx", "x");

        Assert.Equal("IsADirectory", Code(await editor.SendAsync("writeFile", "/home/dir", ("content", "x"), ("create", true), ("overwrite", true))));
        Assert.Equal("NotADirectory", Code(await editor.SendAsync("writeFile", "/home/a.cx/b.cx", ("content", "x"), ("create", true), ("overwrite", true))));
        Assert.Equal("FileExists", Code(await editor.SendAsync("writeFile", "/home/a.cx", ("content", "x"), ("create", true), ("overwrite", false))));
        Assert.Equal("NotFound", Code(await editor.SendAsync("writeFile", "/home/new.cx", ("content", "x"), ("create", false), ("overwrite", false))));
        Assert.Equal("NoPermissions", Code(await editor.SendAsync("writeFile", "/home", ("content", "x"), ("create", true), ("overwrite", true))));
    }

    [Fact]
    public async Task CreateDirectory_creates_empty_directories_and_parents()
    {
        var editor = EditorTestSetup.CreateHarness();

        Assert.Null(Code(await editor.SendAsync("createDirectory", "/home/tools/net")));

        Assert.Equal(new[] { "tools", "tools/net" }, editor.Files.ListDirectories("home"));
        Assert.Empty(editor.Files.ListFiles("home"));
    }

    [Fact]
    public async Task CreateDirectory_refuses_what_it_cannot_create()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "a.cx", "x");
        editor.Files.CreateDirectory("home", "dir");

        Assert.Equal("FileExists", Code(await editor.SendAsync("createDirectory", "/home/dir")));
        Assert.Equal("FileExists", Code(await editor.SendAsync("createDirectory", "/home/a.cx")));
        Assert.Equal("NotADirectory", Code(await editor.SendAsync("createDirectory", "/home/a.cx/sub")));
        Assert.Equal("NoPermissions", Code(await editor.SendAsync("createDirectory", "/home")));    // servers are not created here
        Assert.Equal("NoPermissions", Code(await editor.SendAsync("createDirectory", "/")));
    }

    // ---- deleting ----

    [Fact]
    public async Task Delete_removes_files_and_empty_directories()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "tools/a.cx", "x");
        editor.Files.CreateDirectory("home", "empty");

        Assert.Null(Code(await editor.SendAsync("delete", "/home/tools/a.cx", ("recursive", false))));
        Assert.Null(Code(await editor.SendAsync("delete", "/home/empty", ("recursive", false))));

        Assert.Empty(editor.Files.ListFiles("home"));
        Assert.Equal(new[] { "tools" }, editor.Files.ListDirectories("home"));
    }

    [Fact]
    public async Task Delete_of_a_directory_with_content_needs_the_recursive_flag()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "tools/net/a.cx", "x");

        Assert.Equal("NoPermissions", Code(await editor.SendAsync("delete", "/home/tools", ("recursive", false))));
        Assert.True(editor.Files.DirectoryExists("home", "tools"));

        Assert.Null(Code(await editor.SendAsync("delete", "/home/tools", ("recursive", true))));
        Assert.Empty(editor.Files.ListFiles("home"));
        Assert.Empty(editor.Files.ListDirectories("home"));
    }

    [Fact]
    public async Task Delete_refuses_servers_and_reports_missing_paths()
    {
        var editor = EditorTestSetup.CreateHarness();

        Assert.Equal("NoPermissions", Code(await editor.SendAsync("delete", "/home", ("recursive", true))));
        Assert.Equal("NoPermissions", Code(await editor.SendAsync("delete", "/", ("recursive", true))));
        Assert.Equal("NotFound", Code(await editor.SendAsync("delete", "/home/nope", ("recursive", true))));
    }

    // ---- renaming ----

    [Fact]
    public async Task Rename_moves_a_file_into_a_new_directory()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "a.cx", "x");

        var response = await editor.SendAsync("rename", "/home/a.cx", ("newPath", "/home/archive/old/a.cx"), ("overwrite", false));

        Assert.Null(Code(response));
        Assert.Equal(new[] { "archive/old/a.cx" }, editor.Files.ListFiles("home"));
    }

    [Fact]
    public async Task Rename_moves_a_directory_with_its_content()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "old/a.cx", "x");
        editor.Files.WriteFile("home", "old/sub/b.cx", "y");

        Assert.Null(Code(await editor.SendAsync("rename", "/home/old", ("newPath", "/home/new"), ("overwrite", false))));

        Assert.Equal(new[] { "new/a.cx", "new/sub/b.cx" }, editor.Files.ListFiles("home"));
    }

    [Fact]
    public async Task Rename_onto_something_that_exists_needs_overwrite_and_the_same_kind()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "a.cx", "from a");
        editor.Files.WriteFile("home", "b.cx", "from b");
        editor.Files.WriteFile("home", "src/s.cx", "1");
        editor.Files.WriteFile("home", "dst/d.cx", "2");

        Assert.Equal("FileExists", Code(await editor.SendAsync("rename", "/home/a.cx", ("newPath", "/home/b.cx"), ("overwrite", false))));
        Assert.Equal("NoPermissions", Code(await editor.SendAsync("rename", "/home/a.cx", ("newPath", "/home/dst"), ("overwrite", true))));

        Assert.Null(Code(await editor.SendAsync("rename", "/home/a.cx", ("newPath", "/home/b.cx"), ("overwrite", true))));
        editor.Files.TryReadFile("home", "b.cx", out var content);
        Assert.Equal("from a", content);

        Assert.Null(Code(await editor.SendAsync("rename", "/home/src", ("newPath", "/home/dst"), ("overwrite", true))));
        Assert.Equal(new[] { "b.cx", "dst/s.cx" }, editor.Files.ListFiles("home"));
    }

    [Fact]
    public async Task Rename_refuses_impossible_moves()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.NetworkService.Scan("home");
        editor.Files.WriteFile("home", "a/b/c.cx", "x");
        editor.Files.WriteFile("home", "f.cx", "x");

        Assert.Equal("NoPermissions", Code(await editor.SendAsync("rename", "/home/a", ("newPath", "/home/a/inner"), ("overwrite", false))));
        Assert.Equal("NoPermissions", Code(await editor.SendAsync("rename", "/home/a/b", ("newPath", "/home/a"), ("overwrite", true))));
        Assert.Equal("NoPermissions", Code(await editor.SendAsync("rename", "/home/f.cx", ("newPath", "/n00dles/f.cx"), ("overwrite", false))));
        Assert.Equal("NotADirectory", Code(await editor.SendAsync("rename", "/home/a/b/c.cx", ("newPath", "/home/f.cx/c.cx"), ("overwrite", false))));
        Assert.Equal("NotFound", Code(await editor.SendAsync("rename", "/home/nope", ("newPath", "/home/other"), ("overwrite", false))));

        Assert.Equal(new[] { "a/b/c.cx", "f.cx" }, editor.Files.ListFiles("home"));
    }

    [Fact]
    public async Task Rename_to_the_same_path_does_nothing()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "a/b.cx", "x");

        Assert.Null(Code(await editor.SendAsync("rename", "/home/a", ("newPath", "/home/a"), ("overwrite", false))));
        Assert.Equal(new[] { "a/b.cx" }, editor.Files.ListFiles("home"));
    }

    // ---- paths and visibility ----

    [Fact]
    public async Task Bad_paths_are_refused_with_a_plain_message()
    {
        var editor = EditorTestSetup.CreateHarness();

        var dots = await editor.SendAsync("stat", "/home/a/../b");
        Assert.Equal("NoPermissions", Code(dots));
        Assert.StartsWith("Path segments must be simple names", Message(dots));

        // Eight levels are fine, nine are not.
        Assert.Equal("NotFound", Code(await editor.SendAsync("stat", "/home/a/b/c/d/e/f/g/h")));
        Assert.Equal("NoPermissions", Code(await editor.SendAsync("stat", "/home/a/b/c/d/e/f/g/h/i")));
    }

    [Fact]
    public async Task Undiscovered_servers_are_hidden_until_they_are_discovered()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("n00dles", "tools/a.cx", "x");

        Assert.Equal("NotFound", Code(await editor.SendAsync("stat", "/n00dles/tools/a.cx")));

        editor.NetworkService.Scan("home");

        Assert.Null(Code(await editor.SendAsync("stat", "/n00dles/tools/a.cx")));
    }

    // ---- the root and timestamps ----

    [Fact]
    public async Task The_root_is_a_directory_that_cannot_be_read_as_a_file()
    {
        var editor = EditorTestSetup.CreateHarness();

        Assert.Equal("directory", Result(await editor.SendAsync("stat", "/"))["type"]!.GetValue<string>());
        Assert.Equal("IsADirectory", Code(await editor.SendAsync("readFile", "/")));
    }

    [Fact]
    public async Task ReadDirectory_of_the_root_lists_only_the_discovered_servers()
    {
        var editor = EditorTestSetup.CreateHarness();

        Assert.Equal(new[] { "home:directory" }, Entries(await editor.SendAsync("readDirectory", "/")));

        editor.NetworkService.Scan("home");

        Assert.Equal(new[] { "home:directory", "n00dles:directory" }, Entries(await editor.SendAsync("readDirectory", "/")));
    }

    [Fact]
    public async Task WriteFile_over_an_existing_file_keeps_its_creation_time_and_updates_its_size()
    {
        var editor = EditorTestSetup.CreateHarness();
        editor.Files.WriteFile("home", "a.cx", "initial content");

        var before = Result(await editor.SendAsync("stat", "/home/a.cx"));

        var write = await editor.SendAsync("writeFile", "/home/a.cx", ("content", "updated content!"), ("create", false), ("overwrite", true));

        var after = Result(await editor.SendAsync("stat", "/home/a.cx"));

        Assert.Null(Code(write));
        Assert.False(Result(write)["created"]!.GetValue<bool>());
        Assert.Equal(Encoding.UTF8.GetByteCount("initial content"), before["size"]!.GetValue<long>());
        Assert.Equal(Encoding.UTF8.GetByteCount("updated content!"), after["size"]!.GetValue<long>());
        Assert.Equal(before["created"]!.GetValue<long>(), after["created"]!.GetValue<long>());

        // The file system reads the real clock here, so only the order of the times can be asserted.
        Assert.True(after["modified"]!.GetValue<long>() >= before["modified"]!.GetValue<long>());
    }
}
