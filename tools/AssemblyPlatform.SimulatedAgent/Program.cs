using System.Text.Json;
using AssemblyPlatform.SimulatedAgent;
using StreamJsonRpc;

// Stands in for a real agent: it speaks the same protocols and follows a script. There is no model behind it.
// It is for tests, and for trying Assembly without an account at a vendor.
using var connection = new JsonRpc(new NewLineDelimitedMessageHandler(
    Console.OpenStandardOutput(),
    Console.OpenStandardInput(),
    new SystemTextJsonFormatter { JsonSerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) }));
var habits = Habits.Read(args);
using var agent = new Agent(connection, habits);
connection.AddLocalRpcTarget(
    agent,
    new JsonRpcTargetOptions { UseSingleObjectParameterDeserialization = true });
connection.StartListening();
await connection.Completion;
if (habits.Lingers)
{
    await Task.Delay(Timeout.Infinite);
}
