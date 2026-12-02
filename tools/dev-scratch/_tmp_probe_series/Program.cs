using System.Reflection;
using TAE32.LLVirtualTest.Core.Sdk;
using TAE32.LLVirtualTest.Infrastructure.VirtualMcu;
foreach (var root in args)
{
    Console.WriteLine("=== " + root);
    var cat = ChipHeaderAddressCatalog.TryLoad(root);
    Console.WriteLine($"bases={cat?.BaseCount} structs={cat?.StructCount}");
    Console.WriteLine($"device={cat?.DeviceHeaderPath}");
    Console.WriteLine($"chip={cat?.ChipHeaderPath}");
    Console.WriteLine($"struct={cat?.ChipStructPath}");
}
