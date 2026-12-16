using System.CommandLine;
using Nexora.Tools;

var root = new RootCommand("Nexora developer tools: migrate, seed, keys.");
root.Subcommands.Add(Commands.Migrate());
root.Subcommands.Add(Commands.Seed());
root.Subcommands.Add(Commands.Keys());
return await root.Parse(args).InvokeAsync();
