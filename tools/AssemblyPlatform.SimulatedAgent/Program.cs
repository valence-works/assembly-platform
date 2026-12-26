using System.Text.Json;
using AssemblyPlatform.SimulatedAgent;
using StreamJsonRpc;

// Stands in for a real agent: it speaks the same protocols and follows a script. There is no model behind it.
// It is for tests, and for trying Assembly without an account at a vendor.
using var connection = new JsonRpc(new NewLineDelimitedMessageHandler(
    Console.OpenStandardOutput(),
    Console.OpenStandardInput(),
    new SystemTextJsonFormatter { JsonSerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) }));
using var agent = new Agent(connection, Habits.Read(args));
connection.AddLocalRpcTarget(
    agent,
    new JsonRpcTargetOptions { UseSingleObjectParameterDeserialization = true });
connection.StartListening();
await connection.Completion;
