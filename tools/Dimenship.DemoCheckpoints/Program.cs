using System.Text;
using Dimenship.Core.Content;
using Dimenship.ShellModel.Demo;

// dotnet run --project tools/Dimenship.DemoCheckpoints -- <content-root> <output-directory>
//
// Plays the publisher demo through and writes a world file and a demo file per beat entered. The
// output directory's old *.world.json and *.demo.json are deleted first, so a beat that was
// removed or renamed leaves no stale checkpoint behind for the shell to offer. Files are written
// as UTF-8 without a byte-order mark, in the text recording gave, so they compare equal to it.

if (args.Length != 2)
{
    Console.Error.WriteLine("usage: Dimenship.DemoCheckpoints <content-root> <output-directory>");
    return 2;
}

var content = new JsonContentSource(new DirectoryContentFileSystem(args[0])).Load();
if (!content.Succeeded)
{
    foreach (var error in content.Errors)
    {
        Console.Error.WriteLine(error);
    }

    return 1;
}

// Campaign is the demo: Free play's vessel with the story's locks on, so the checkpoints carry them.
var scenario = content.Scenarios.Single(s => s.Id == "campaign");
var recorded = DemoCheckpoints.Record(content.Catalog!, scenario);

Directory.CreateDirectory(args[1]);
foreach (var old in Directory.GetFiles(args[1], "*.world.json").Concat(Directory.GetFiles(args[1], "*.demo.json")))
{
    File.Delete(old);
}

var utf8 = new UTF8Encoding(false);
foreach (var checkpoint in recorded)
{
    File.WriteAllText(Path.Combine(args[1], DemoCheckpoints.WorldFile(checkpoint.Stem)), checkpoint.World, utf8);
    File.WriteAllText(Path.Combine(args[1], DemoCheckpoints.DemoFile(checkpoint.Stem)), checkpoint.Demo, utf8);
    Console.WriteLine($"{checkpoint.Stem}  world {checkpoint.World.Length} chars  demo {checkpoint.Demo.Length} chars");
}

return 0;
