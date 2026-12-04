using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TAE32.LLVirtualTest.Core.Entities;
using TAE32.LLVirtualTest.Infrastructure.Data;
using TAE32.LLVirtualTest.Infrastructure.TestEngine;

namespace TAE32.LLVirtualTest.Tests.TestEngine.Generate;

/// <summary>
/// F561 I2C: generator follows LL body semantics; chip DB only for address/mask mapping.
/// Covers LOOP peri collision, bare Enable→I2CEN, W1C ClearAll, SetBaudRate, GetMode/MSTCH.
/// </summary>
public class F561I2cLlSemanticGenerateTests
{
    private static string? FindF561I2cHeader()
    {
        var relative = Path.Combine(
            "SDKContent", "TAE32F561x_FW_AlphaV2.0.0",
            "Drivers", "TAE32F561x_Driver", "LL", "tae32f561x_ll_i2c.h");
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && dir is not null; i++, dir = dir.Parent)
        {
            var probe = Path.Combine(dir.FullName, relative);
            if (File.Exists(probe)) return probe;
        }

        var cwd = Path.Combine(Directory.GetCurrentDirectory(), relative);
        return File.Exists(cwd) ? cwd : null;
    }

    private static async Task<(DbContextOptions<AppDbContext> Options, Guid FnId, Microsoft.Data.Sqlite.SqliteConnection Conn)>
        SeedAsync(string functionName, string signature, Action<AppDbContext, Guid>? extra = null)
    {
        var path = FindF561I2cHeader();
        path.Should().NotBeNull("F561 I2C LL header");

        var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var projectId = Guid.NewGuid();
        var fnId = Guid.NewGuid();
        var i2cRegId = Guid.NewGuid();
        var spiRegId = Guid.NewGuid();

        await using (var init = new AppDbContext(options))
        {
            await init.Database.EnsureCreatedAsync();
            init.SdkProjects.Add(new SdkProject
            {
                Id = projectId, Name = "f561",
                SdkRootPath = Path.GetDirectoryName(path!)!,
                ScanResultsPath = Path.GetDirectoryName(path!)!,
                IsActive = true
            });
            init.PeripheralInstances.Add(new PeripheralInstance
            {
                Id = Guid.NewGuid(), SdkProjectId = projectId,
                Name = "I2C0", ModuleName = "I2C", NaturalKey = "I2C0"
            });
            // Cross-peri ENABLE.LOOP collision (real DB shape).
            init.RegisterDefinitions.Add(new RegisterDefinition
            {
                Id = spiRegId, SdkProjectId = projectId,
                StructName = "SPI_TypeDef", MemberName = "ENABLE",
                DefinitionFile = path!, NaturalKey = "SPI.ENABLE"
            });
            init.RegisterDefinitions.Add(new RegisterDefinition
            {
                Id = i2cRegId, SdkProjectId = projectId,
                StructName = "I2C0_Type", MemberName = "ENABLE",
                DefinitionFile = path!, NaturalKey = "I2C0.ENABLE"
            });
            init.RegisterFields.AddRange(
                new RegisterField
                {
                    RegisterDefinitionId = spiRegId, Name = "LOOP", BitPosition = 7,
                    Mask = 0x80, MskMacroName = "SPI0_ENABLE_LOOP_Msk", NaturalKey = "SPI.LOOP"
                },
                new RegisterField
                {
                    RegisterDefinitionId = i2cRegId, Name = "LOOP", BitPosition = 23,
                    Mask = 0x800000, MskMacroName = "I2C0_ENABLE_LOOP_Msk", NaturalKey = "I2C.LOOP"
                },
                new RegisterField
                {
                    RegisterDefinitionId = i2cRegId, Name = "I2CEN", BitPosition = 0,
                    Mask = 0x1, MskMacroName = "I2C0_ENABLE_I2CEN_Msk", NaturalKey = "I2C.I2CEN"
                },
                new RegisterField
                {
                    RegisterDefinitionId = i2cRegId, Name = "PMEN", BitPosition = 20,
                    Mask = 0x100000, MskMacroName = "I2C0_ENABLE_PMEN_Msk", NaturalKey = "I2C.PMEN"
                },
                new RegisterField
                {
                    RegisterDefinitionId = i2cRegId, Name = "MSTCH", BitPosition = 16,
                    Mask = 0x10000, MskMacroName = "I2C0_ENABLE_MSTCH_Msk", NaturalKey = "I2C.MSTCH"
                });

            var ret = signature.StartsWith("uint32_t", StringComparison.Ordinal) ? "uint32_t" : "void";
            var fn = new LlFunction
            {
                Id = fnId,
                SdkProjectId = projectId,
                FunctionName = functionName,
                PeripheralName = "I2C",
                ReturnType = ret,
                Parameters = signature.Contains('(')
                    ? signature[(signature.IndexOf('(') + 1)..signature.IndexOf(')')]
                    : "I2C_TypeDef *I2Cx",
                Signature = signature,
                Form = "inline",
                FilePath = path!,
                NaturalKey = path + "|" + functionName,
                ParseParameters =
                {
                    new LlFunctionParameter
                    {
                        Name = "I2Cx", Type = signature.Contains("const")
                            ? "const I2C_TypeDef *"
                            : "I2C_TypeDef *",
                        Position = 0, IsPointer = true
                    }
                }
            };
            init.LlFunctions.Add(fn);
            extra?.Invoke(init, fnId);
            // Extra may need the tracked entity — re-apply params via local reference if empty.
            if (fn.ParseParameters.Count == 1 && signature.Contains("PclkFreq", StringComparison.Ordinal))
            {
                fn.ParseParameters.Add(new LlFunctionParameter
                {
                    Name = "PclkFreq", Type = "uint32_t", Position = 1
                });
                fn.ParseParameters.Add(new LlFunctionParameter
                {
                    Name = "BaudRate", Type = "uint32_t", Position = 2
                });
                fn.ParseParameters.Add(new LlFunctionParameter
                {
                    Name = "DutyPercent", Type = "uint32_t", Position = 3
                });
            }

            await init.SaveChangesAsync();
        }

        return (options, fnId, conn);
    }

    [Fact]
    public async Task Generate_EnableLoopback_Uses_I2C_LOOP_Mask_Not_SPI()
    {
        var (options, fnId, conn) = await SeedAsync(
            "LL_I2C_EnableLoopback",
            "void LL_I2C_EnableLoopback(I2C_TypeDef *I2Cx)");
        try
        {
            var generator = new LlTestCaseGenerator(new SharedConnectionFactory(options));
            var cases = await generator.GenerateAsync(fnId);
            var semantic = cases.First(c => c.Name.Contains("enable-check", StringComparison.OrdinalIgnoreCase));
            var assert = semantic.Assertions.First(a => a.Kind == LlAssertionKind.RegisterValue);
            assert.ExpectedMask.Should().Be(0x800000u);
            assert.ExpectedHex.Should().BeEquivalentTo("0x800000");
            assert.RuleSourceDetail.Should().Contain("I2C0_ENABLE_LOOP_Msk");
            assert.RuleSourceDetail.Should().NotContain("(reg&0x80)");
        }
        finally
        {
            await conn.DisposeAsync();
        }
    }

    [Fact]
    public async Task Generate_Enable_Uses_I2CEN_Not_PMEN()
    {
        var (options, fnId, conn) = await SeedAsync(
            "LL_I2C_Enable",
            "void LL_I2C_Enable(I2C_TypeDef *I2Cx)");
        try
        {
            var generator = new LlTestCaseGenerator(new SharedConnectionFactory(options));
            var cases = await generator.GenerateAsync(fnId);
            var semantic = cases.First(c =>
                c.Assertions.Any(a => a.Kind == LlAssertionKind.RegisterValue));
            semantic.Name.Should().Contain("I2CEN");
            var assert = semantic.Assertions.First(a => a.Kind == LlAssertionKind.RegisterValue);
            assert.ExpectedMask.Should().Be(0x1u);
            assert.RuleSourceDetail.Should().NotContain("PMEN");
        }
        finally
        {
            await conn.DisposeAsync();
        }
    }

    [Fact]
    public async Task Generate_ClearAllIntrFlags_Masks_Written_W1C_Bits_Only()
    {
        var (options, fnId, conn) = await SeedAsync(
            "LL_I2C_ClearAllIntrFlags",
            "void LL_I2C_ClearAllIntrFlags(I2C_TypeDef *I2Cx)");
        try
        {
            var generator = new LlTestCaseGenerator(new SharedConnectionFactory(options));
            var cases = await generator.GenerateAsync(fnId);
            var clear = cases.First(c => c.Name.Contains("clear-check", StringComparison.OrdinalIgnoreCase));
            var assert = clear.Assertions.First(a => a.Kind == LlAssertionKind.RegisterValue);
            assert.ExpectedHex.Should().BeEquivalentTo("0x0");
            assert.ExpectedMask.Should().Be(0x00FFFFFCu);
            assert.RuleSourceDetail.Should().Contain("0xFFFFFC");
        }
        finally
        {
            await conn.DisposeAsync();
        }
    }

    [Fact]
    public async Task Generate_SetBaudRate_NonZero_Params_And_BAUD_Assert()
    {
        var (options, fnId, conn) = await SeedAsync(
            "LL_I2C_SetBaudRate",
            "void LL_I2C_SetBaudRate(I2C_TypeDef *I2Cx, uint32_t PclkFreq, uint32_t BaudRate, uint32_t DutyPercent)");
        try
        {
            var generator = new LlTestCaseGenerator(new SharedConnectionFactory(options));
            var cases = await generator.GenerateAsync(fnId);
            var write = cases.First(c => c.Name.Contains("BAUD", StringComparison.OrdinalIgnoreCase));
            write.Status.Should().Be(nameof(LlTestCaseStatus.Ready));
            write.Parameters.Should().Contain(p =>
                p.Name == "BaudRate" && p.ValueExpression != "0");
            write.Parameters.Should().Contain(p =>
                p.Name == "PclkFreq" && p.ValueExpression != "0");
            write.Assertions.Should().Contain(a =>
                a.Kind == LlAssertionKind.RegisterValue && a.MemberName == "BAUD");
        }
        finally
        {
            await conn.DisposeAsync();
        }
    }

    [Fact]
    public async Task Generate_GetMode_Seeds_Mode_Bit_Not_I2CEN()
    {
        var (options, fnId, conn) = await SeedAsync(
            "LL_I2C_GetMode",
            "uint32_t LL_I2C_GetMode(const I2C_TypeDef *I2Cx)");
        try
        {
            var generator = new LlTestCaseGenerator(new SharedConnectionFactory(options));
            var cases = await generator.GenerateAsync(fnId);
            var read = cases.First(c => c.Name.Contains("OR_MSK", StringComparison.OrdinalIgnoreCase)
                                        || c.Name.Contains("read-check", StringComparison.OrdinalIgnoreCase));
            var ret = read.Assertions.First(a => a.Kind == LlAssertionKind.ReturnValue);
            // Lowest mode bit among PMEN|SMHEN|SMARPEN — not I2CEN (0x1).
            Convert.ToUInt32(ret.ExpectedHex, 16).Should().NotBe(0x1u);
            read.InitialRegisters.First().ValueHex.Should().NotBeEquivalentTo("0x1");
        }
        finally
        {
            await conn.DisposeAsync();
        }
    }

    [Fact]
    public async Task Generate_GetRxClockStretchingMode_Shifts_MSTCH()
    {
        var (options, fnId, conn) = await SeedAsync(
            "LL_I2C_GetRxClockStretchingMode",
            "uint32_t LL_I2C_GetRxClockStretchingMode(const I2C_TypeDef *I2Cx)");
        try
        {
            var generator = new LlTestCaseGenerator(new SharedConnectionFactory(options));
            var cases = await generator.GenerateAsync(fnId);
            var read = cases.First(c => c.Name.Contains("MSTCH", StringComparison.OrdinalIgnoreCase)
                                        || c.Name.Contains("read-check", StringComparison.OrdinalIgnoreCase));
            var ret = read.Assertions.First(a => a.Kind == LlAssertionKind.ReturnValue);
            ret.ExpectedHex.Should().BeEquivalentTo("0x1");
            Convert.ToUInt32(read.InitialRegisters.First().ValueHex, 16).Should().Be(0x10000u);
        }
        finally
        {
            await conn.DisposeAsync();
        }
    }

    private sealed class SharedConnectionFactory : IDbContextFactory<AppDbContext>
    {
        private readonly DbContextOptions<AppDbContext> _options;
        public SharedConnectionFactory(DbContextOptions<AppDbContext> options) => _options = options;
        public AppDbContext CreateDbContext() => new(_options);
    }
}
