using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TAE32.LLVirtualTest.Core.Entities;
using TAE32.LLVirtualTest.Infrastructure.Data;
using TAE32.LLVirtualTest.Infrastructure.TestEngine;

namespace TAE32.LLVirtualTest.Tests.TestEngine.Generate;

public class LlTestCaseGeneratorNestedWriteTests
{
    [Fact]
    public async Task Generate_Hrpwm_Slv_SetCounterMode_Produces_WriteCheck_Without_Get()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tae32_hrpwm_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var chip = Path.Combine(dir, "tae32g58xx_chip.h");
        File.WriteAllText(chip, """
            #define HRPWM_SLV0_PWMCR0_CONT_Pos        (3UL)
            #define HRPWM_SLV0_PWMCR0_CONT_Msk        (0x8UL)
            #define HRPWM_SLV0_PWMCR0_CONT_Val        (0x1UL)
            """);
        var path = Path.Combine(dir, "tae32g58xx_ll_hrpwm.h");
        File.WriteAllText(path, """
            #include "tae32g58xx_chip.h"
            #define LL_HRPWM_PWMx_NUMS (8U)
            __STATIC_INLINE void LL_HRPWM_SLV_SetCounterMode(HRPWM_TypeDef *HRPWMx, uint32_t Pwmx, uint32_t Mode)
            {
                MODIFY_REG(HRPWMx->PWM[(Pwmx) % LL_HRPWM_PWMx_NUMS].REG.PWMCR0,
                        HRPWM_SLV0_PWMCR0_CONT_Msk, (((Mode) & HRPWM_SLV0_PWMCR0_CONT_Val) << HRPWM_SLV0_PWMCR0_CONT_Pos));
            }
            """);

        var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa01");
        var fnId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb01");

        await using (var init = new AppDbContext(options))
        {
            await init.Database.EnsureCreatedAsync();
            init.SdkProjects.Add(new SdkProject
            {
                Id = projectId,
                Name = "t",
                SdkRootPath = dir,
                ScanResultsPath = dir,
                IsActive = true
            });
            for (var i = 0; i < 8; i++)
            {
                var instId = Guid.Parse($"cccccccc-cccc-cccc-cccc-cccccccccc{i:D2}");
                var regId = Guid.Parse($"dddddddd-dddd-dddd-dddd-dddddddddd{i:D2}");
                init.PeripheralInstances.Add(new PeripheralInstance
                {
                    Id = instId,
                    SdkProjectId = projectId,
                    Name = $"HRPWM_SLV{i}",
                    ModuleName = "HRPWM",
                    NaturalKey = $"HRPWM_SLV{i}",
                    BaseAddress = 0x4003B100u + (uint)i * 0x100u
                });
                init.RegisterDefinitions.Add(new RegisterDefinition
                {
                    Id = regId,
                    SdkProjectId = projectId,
                    PeripheralInstanceId = instId,
                    StructName = "HRPWM_SLV_Type",
                    MemberName = "PWMCR0",
                    DefinitionFile = chip,
                    NaturalKey = $"HRPWM_SLV{i}.PWMCR0",
                    AbsoluteAddress = 0x4003B100u + (uint)i * 0x100u
                });
                init.RegisterFields.Add(new RegisterField
                {
                    RegisterDefinitionId = regId,
                    Name = "CONT",
                    BitPosition = 3,
                    Mask = 0x8,
                    NaturalKey = "CONT"
                });
            }

            init.LlFunctions.Add(new LlFunction
            {
                Id = fnId,
                SdkProjectId = projectId,
                FunctionName = "LL_HRPWM_SLV_SetCounterMode",
                PeripheralName = "HRPWM",
                ReturnType = "void",
                Parameters = "HRPWM_TypeDef *HRPWMx, uint32_t Pwmx, uint32_t Mode",
                Signature = "void LL_HRPWM_SLV_SetCounterMode(HRPWM_TypeDef *HRPWMx, uint32_t Pwmx, uint32_t Mode)",
                Form = "inline",
                FilePath = path,
                ParseParameters =
                [
                    new LlFunctionParameter { Name = "HRPWMx", Type = "HRPWM_TypeDef *", Position = 0 },
                    new LlFunctionParameter { Name = "Pwmx", Type = "uint32_t", Position = 1 },
                    new LlFunctionParameter { Name = "Mode", Type = "uint32_t", Position = 2 }
                ]
            });
            await init.SaveChangesAsync();
        }

        var generator = new LlTestCaseGenerator(new SharedConnectionFactory(options));
        var cases = await generator.GenerateAsync(fnId);

        var writeChecks = cases
            .Where(c => c.Name.Contains("/write-check", StringComparison.OrdinalIgnoreCase))
            .ToList();
        writeChecks.Should().ContainSingle("one representative nested write-check from LL body");
        writeChecks.Should().OnlyContain(c =>
            c.Assertions.Any(a => a.Kind == LlAssertionKind.RegisterValue));
        writeChecks.Should().OnlyContain(c =>
            c.Assertions.All(a =>
                a.Kind == LlAssertionKind.RegisterValue || a.Kind == LlAssertionKind.Timeout));
        writeChecks.Should().Contain(c =>
            c.InitialRegisters.Any(r => r.InstanceName.StartsWith("HRPWM_SLV", StringComparison.OrdinalIgnoreCase)
                                         && r.MemberName == "PWMCR0"));
        writeChecks.Should().Contain(c =>
            c.Parameters.Any(p => p.Name == "Pwmx" && p.ValueExpression == "0"));
        writeChecks.Should().NotContain(c =>
            c.Assertions.All(a => a.Kind == LlAssertionKind.Timeout));

        Directory.Delete(dir, true);
        await conn.DisposeAsync();
    }

    [Fact]
    public async Task Generate_Hrpwm_Mst_SetCounterMode_Nested_Master_Path()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tae32_hrpwm_mst_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var chip = Path.Combine(dir, "tae32g58xx_chip.h");
        File.WriteAllText(chip, """
            #define HRPWM_MST_MCR0_CONT_Pos        (3UL)
            #define HRPWM_MST_MCR0_CONT_Msk        (0x8UL)
            """);
        var path = Path.Combine(dir, "tae32g58xx_ll_hrpwm.h");
        File.WriteAllText(path, """
            #include "tae32g58xx_chip.h"
            __STATIC_INLINE void LL_HRPWM_MST_SetCounterMode(HRPWM_TypeDef *HRPWMx, uint32_t Mode)
            {
                MODIFY_REG(HRPWMx->Master.MCR0, HRPWM_MST_MCR0_CONT_Msk,
                        (((Mode) & HRPWM_MST_MCR0_CONT_Msk) << HRPWM_MST_MCR0_CONT_Pos));
            }
            """);

        var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa02");
        var fnId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb02");
        var instId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccc90");
        var regId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd90");

        await using (var init = new AppDbContext(options))
        {
            await init.Database.EnsureCreatedAsync();
            init.SdkProjects.Add(new SdkProject
            {
                Id = projectId, Name = "t", SdkRootPath = dir, ScanResultsPath = dir, IsActive = true
            });
            init.PeripheralInstances.Add(new PeripheralInstance
            {
                Id = instId, SdkProjectId = projectId, Name = "HRPWM_MST", ModuleName = "HRPWM",
                NaturalKey = "HRPWM_MST", BaseAddress = 0x4003B000
            });
            init.RegisterDefinitions.Add(new RegisterDefinition
            {
                Id = regId, SdkProjectId = projectId, PeripheralInstanceId = instId,
                StructName = "HRPWM_MST_Type", MemberName = "MCR0", DefinitionFile = chip,
                NaturalKey = "HRPWM_MST.MCR0", AbsoluteAddress = 0x4003B000
            });
            init.RegisterFields.Add(new RegisterField
            {
                RegisterDefinitionId = regId, Name = "CONT", BitPosition = 3, Mask = 0x8, NaturalKey = "CONT"
            });
            init.LlFunctions.Add(new LlFunction
            {
                Id = fnId, SdkProjectId = projectId, FunctionName = "LL_HRPWM_MST_SetCounterMode",
                PeripheralName = "HRPWM", ReturnType = "void",
                Parameters = "HRPWM_TypeDef *HRPWMx, uint32_t Mode",
                Signature = "void LL_HRPWM_MST_SetCounterMode(HRPWM_TypeDef *HRPWMx, uint32_t Mode)",
                Form = "inline", FilePath = path,
                ParseParameters =
                [
                    new LlFunctionParameter { Name = "HRPWMx", Type = "HRPWM_TypeDef *", Position = 0 },
                    new LlFunctionParameter { Name = "Mode", Type = "uint32_t", Position = 1 }
                ]
            });
            await init.SaveChangesAsync();
        }

        var generator = new LlTestCaseGenerator(new SharedConnectionFactory(options));
        var cases = await generator.GenerateAsync(fnId);
        var writeChecks = cases.Where(c => c.Name.Contains("write-check", StringComparison.OrdinalIgnoreCase)).ToList();
        writeChecks.Should().NotBeEmpty();
        writeChecks.Should().Contain(c =>
            c.InitialRegisters.Any(r => r.InstanceName == "HRPWM_MST" && r.MemberName == "MCR0"));

        Directory.Delete(dir, true);
        await conn.DisposeAsync();
    }

    [Fact]
    public async Task Generate_Generic_Module_ArrayPath_Uses_Mask_Peri_Not_Hrpwm_Only()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tae32_genarr_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var chip = Path.Combine(dir, "tae32g58xx_chip.h");
        File.WriteAllText(chip, """
            #define FOO_CH0_CR_EN_Pos (0UL)
            #define FOO_CH0_CR_EN_Msk (0x1UL)
            #define FOO_CH0_CR_EN_Val (0x1UL)
            """);
        var path = Path.Combine(dir, "tae32g58xx_ll_foo.h");
        File.WriteAllText(path, """
            #include "tae32g58xx_chip.h"
            #define LL_FOO_CHx_NUMS (4U)
            __STATIC_INLINE void LL_FOO_CH_SetEnable(FOO_TypeDef *FOOx, uint32_t Chx, uint32_t Mode)
            {
                MODIFY_REG(FOOx->CH[(Chx) % LL_FOO_CHx_NUMS].REG.CR,
                        FOO_CH0_CR_EN_Msk, (((Mode) & FOO_CH0_CR_EN_Val) << FOO_CH0_CR_EN_Pos));
            }
            """);

        var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa03");
        var fnId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb03");

        await using (var init = new AppDbContext(options))
        {
            await init.Database.EnsureCreatedAsync();
            init.SdkProjects.Add(new SdkProject
            {
                Id = projectId, Name = "t", SdkRootPath = dir, ScanResultsPath = dir, IsActive = true
            });
            for (var i = 0; i < 4; i++)
            {
                var instId = Guid.Parse($"cccccccc-cccc-cccc-cccc-cccccccccd{i:D2}");
                var regId = Guid.Parse($"dddddddd-dddd-dddd-dddd-ddddddddde{i:D2}");
                init.PeripheralInstances.Add(new PeripheralInstance
                {
                    Id = instId, SdkProjectId = projectId, Name = $"FOO_CH{i}", ModuleName = "FOO",
                    NaturalKey = $"FOO_CH{i}", BaseAddress = 0x40010000u + (uint)i * 0x100u
                });
                init.RegisterDefinitions.Add(new RegisterDefinition
                {
                    Id = regId, SdkProjectId = projectId, PeripheralInstanceId = instId,
                    StructName = "FOO_CH_Type", MemberName = "CR", DefinitionFile = chip,
                    NaturalKey = $"FOO_CH{i}.CR", AbsoluteAddress = 0x40010000u + (uint)i * 0x100u
                });
                init.RegisterFields.Add(new RegisterField
                {
                    RegisterDefinitionId = regId, Name = "EN", BitPosition = 0, Mask = 0x1, NaturalKey = "EN"
                });
            }

            init.LlFunctions.Add(new LlFunction
            {
                Id = fnId, SdkProjectId = projectId, FunctionName = "LL_FOO_CH_SetEnable",
                PeripheralName = "FOO", ReturnType = "void",
                Parameters = "FOO_TypeDef *FOOx, uint32_t Chx, uint32_t Mode",
                Signature = "void LL_FOO_CH_SetEnable(FOO_TypeDef *FOOx, uint32_t Chx, uint32_t Mode)",
                Form = "inline", FilePath = path,
                ParseParameters =
                [
                    new LlFunctionParameter { Name = "FOOx", Type = "FOO_TypeDef *", Position = 0 },
                    new LlFunctionParameter { Name = "Chx", Type = "uint32_t", Position = 1 },
                    new LlFunctionParameter { Name = "Mode", Type = "uint32_t", Position = 2 }
                ]
            });
            await init.SaveChangesAsync();
        }

        var cases = await new LlTestCaseGenerator(new SharedConnectionFactory(options)).GenerateAsync(fnId);
        var writeChecks = cases.Where(c => c.Name.Contains("write-check", StringComparison.OrdinalIgnoreCase)).ToList();
        writeChecks.Should().NotBeEmpty("generic CH[i].REG.CR must generate write-check");
        writeChecks.Should().Contain(c =>
            c.InitialRegisters.Any(r => r.InstanceName.StartsWith("FOO_CH", StringComparison.OrdinalIgnoreCase)));
        writeChecks.Should().Contain(c =>
            c.Parameters.Any(p => p.Name == "Chx"));
        writeChecks.Should().NotContain(c =>
            c.InitialRegisters.Any(r => r.InstanceName.StartsWith("HRPWM", StringComparison.OrdinalIgnoreCase)));

        Directory.Delete(dir, true);
        await conn.DisposeAsync();
    }

    [Fact]
    public async Task Generate_Enable_Disable_ArrayPath_Produces_Full_Write_Monitoring()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tae32_enarr_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var chip = Path.Combine(dir, "tae32g58xx_chip.h");
        File.WriteAllText(chip, """
            #define FOO_CH0_CR_EN_Pos (0UL)
            #define FOO_CH0_CR_EN_Msk (0x1UL)
            """);
        var path = Path.Combine(dir, "tae32g58xx_ll_foo.h");
        File.WriteAllText(path, """
            #include "tae32g58xx_chip.h"
            #define LL_FOO_CHx_NUMS (4U)
            __STATIC_INLINE void LL_FOO_CH_Enable(FOO_TypeDef *FOOx, uint32_t Chx)
            {
                SET_BIT(FOOx->CH[(Chx) % LL_FOO_CHx_NUMS].REG.CR, FOO_CH0_CR_EN_Msk);
            }
            __STATIC_INLINE void LL_FOO_CH_Disable(FOO_TypeDef *FOOx, uint32_t Chx)
            {
                CLEAR_BIT(FOOx->CH[(Chx) % LL_FOO_CHx_NUMS].REG.CR, FOO_CH0_CR_EN_Msk);
            }
            """);

        var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var projectId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa04");
        var enableId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb04");
        var disableId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb05");

        await using (var init = new AppDbContext(options))
        {
            await init.Database.EnsureCreatedAsync();
            init.SdkProjects.Add(new SdkProject
            {
                Id = projectId, Name = "t", SdkRootPath = dir, ScanResultsPath = dir, IsActive = true
            });
            for (var i = 0; i < 4; i++)
            {
                var instId = Guid.Parse($"cccccccc-cccc-cccc-cccc-ccccccccce{i:D2}");
                var regId = Guid.Parse($"dddddddd-dddd-dddd-dddd-dddddddddf{i:D2}");
                init.PeripheralInstances.Add(new PeripheralInstance
                {
                    Id = instId, SdkProjectId = projectId, Name = $"FOO_CH{i}", ModuleName = "FOO",
                    NaturalKey = $"FOO_CH{i}", BaseAddress = 0x40020000u + (uint)i * 0x100u
                });
                init.RegisterDefinitions.Add(new RegisterDefinition
                {
                    Id = regId, SdkProjectId = projectId, PeripheralInstanceId = instId,
                    StructName = "FOO_CH_Type", MemberName = "CR", DefinitionFile = chip,
                    NaturalKey = $"FOO_CH{i}.CR", AbsoluteAddress = 0x40020000u + (uint)i * 0x100u
                });
                init.RegisterFields.Add(new RegisterField
                {
                    RegisterDefinitionId = regId, Name = "EN", BitPosition = 0, Mask = 0x1, NaturalKey = "EN"
                });
            }

            init.LlFunctions.AddRange(
                new LlFunction
                {
                    Id = enableId, SdkProjectId = projectId, FunctionName = "LL_FOO_CH_Enable",
                    PeripheralName = "FOO", ReturnType = "void",
                    Parameters = "FOO_TypeDef *FOOx, uint32_t Chx",
                    Signature = "void LL_FOO_CH_Enable(FOO_TypeDef *FOOx, uint32_t Chx)",
                    Form = "inline", FilePath = path,
                    NaturalKey = path + "|LL_FOO_CH_Enable",
                    ParseParameters =
                    [
                        new LlFunctionParameter { Name = "FOOx", Type = "FOO_TypeDef *", Position = 0 },
                        new LlFunctionParameter { Name = "Chx", Type = "uint32_t", Position = 1 }
                    ]
                },
                new LlFunction
                {
                    Id = disableId, SdkProjectId = projectId, FunctionName = "LL_FOO_CH_Disable",
                    PeripheralName = "FOO", ReturnType = "void",
                    Parameters = "FOO_TypeDef *FOOx, uint32_t Chx",
                    Signature = "void LL_FOO_CH_Disable(FOO_TypeDef *FOOx, uint32_t Chx)",
                    Form = "inline", FilePath = path,
                    NaturalKey = path + "|LL_FOO_CH_Disable",
                    ParseParameters =
                    [
                        new LlFunctionParameter { Name = "FOOx", Type = "FOO_TypeDef *", Position = 0 },
                        new LlFunctionParameter { Name = "Chx", Type = "uint32_t", Position = 1 }
                    ]
                });
            await init.SaveChangesAsync();
        }

        var generator = new LlTestCaseGenerator(new SharedConnectionFactory(options));
        var enableCases = await generator.GenerateAsync(enableId);
        var disableCases = await generator.GenerateAsync(disableId);

        var enableChecks = enableCases
            .Where(c => c.Name.Contains("enable-check", StringComparison.OrdinalIgnoreCase))
            .ToList();
        enableChecks.Should().ContainSingle();
        enableChecks.Should().OnlyContain(c =>
            c.Assertions.Any(a => a.Kind == LlAssertionKind.RegisterValue)
            && c.Assertions.All(a =>
                a.Kind == LlAssertionKind.RegisterValue || a.Kind == LlAssertionKind.Timeout));
        enableChecks.Should().Contain(c =>
            c.InitialRegisters.Any(r => r.InstanceName.StartsWith("FOO_CH", StringComparison.OrdinalIgnoreCase)));
        enableChecks.Should().Contain(c => c.Parameters.Any(p => p.Name == "Chx"));

        var disableChecks = disableCases
            .Where(c => c.Name.Contains("disable-check", StringComparison.OrdinalIgnoreCase))
            .ToList();
        disableChecks.Should().ContainSingle();
        disableChecks.Should().OnlyContain(c =>
            c.Assertions.Any(a => a.Kind == LlAssertionKind.RegisterValue)
            && c.Assertions.All(a =>
                a.Kind == LlAssertionKind.RegisterValue || a.Kind == LlAssertionKind.Timeout));

        Directory.Delete(dir, true);
        await conn.DisposeAsync();
    }

    [Fact]
    public async Task Generate_Sequential_Dual_WriteReg_Asserts_Both_Members()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tae32_dualwr_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var chip = Path.Combine(dir, "tae32g58xx_chip.h");
        File.WriteAllText(chip, "/* chip */\n");
        var path = Path.Combine(dir, "tae32g58xx_ll_foo.h");
        File.WriteAllText(path, """
            #include "tae32g58xx_chip.h"
            __STATIC_INLINE void LL_FOO_COM_SetTrigEvt(FOO_TypeDef *FOOx, uint64_t Evt)
            {
                WRITE_REG(FOOx->Common.TRGR0, ((Evt) & 0xFFFFFFFFUL));
                WRITE_REG(FOOx->Common.TRGR1, ((Evt) >> 32ULL));
            }
            """);

        var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var projectId = Guid.NewGuid();
        var fnId = Guid.NewGuid();

        await using (var init = new AppDbContext(options))
        {
            await init.Database.EnsureCreatedAsync();
            init.SdkProjects.Add(new SdkProject
            {
                Id = projectId, Name = "t", SdkRootPath = dir, ScanResultsPath = dir, IsActive = true
            });
            var instId = Guid.NewGuid();
            init.PeripheralInstances.Add(new PeripheralInstance
            {
                Id = instId, SdkProjectId = projectId, Name = "FOO_COM", ModuleName = "FOO",
                NaturalKey = "FOO_COM", BaseAddress = 0x40021000u
            });
            foreach (var mem in new[] { "TRGR0", "TRGR1" })
            {
                init.RegisterDefinitions.Add(new RegisterDefinition
                {
                    Id = Guid.NewGuid(), SdkProjectId = projectId, PeripheralInstanceId = instId,
                    StructName = "FOO_COM_Type", MemberName = mem, DefinitionFile = chip,
                    NaturalKey = $"FOO_COM.{mem}", AbsoluteAddress = 0x40021000u
                });
            }

            init.LlFunctions.Add(new LlFunction
            {
                Id = fnId, SdkProjectId = projectId, FunctionName = "LL_FOO_COM_SetTrigEvt",
                PeripheralName = "FOO", ReturnType = "void",
                Parameters = "FOO_TypeDef *FOOx, uint64_t Evt",
                Signature = "void LL_FOO_COM_SetTrigEvt(FOO_TypeDef *FOOx, uint64_t Evt)",
                Form = "inline", FilePath = path,
                ParseParameters =
                [
                    new LlFunctionParameter { Name = "FOOx", Type = "FOO_TypeDef *", Position = 0 },
                    new LlFunctionParameter { Name = "Evt", Type = "uint64_t", Position = 1 }
                ]
            });
            await init.SaveChangesAsync();
        }

        var cases = await new LlTestCaseGenerator(new SharedConnectionFactory(options)).GenerateAsync(fnId);
        var writes = cases.Where(c => c.Name.Contains("write-check", StringComparison.OrdinalIgnoreCase)).ToList();
        var dual = writes.Should().ContainSingle(c =>
            c.Assertions.Any(a => a.Kind == LlAssertionKind.RegisterValue && a.MemberName == "TRGR0")
            && c.Assertions.Any(a => a.Kind == LlAssertionKind.RegisterValue && a.MemberName == "TRGR1")).Subject;
        dual.Assertions.Should().Contain(a => a.MemberName == "TRGR1" && a.ExpectedHex == "0x1");
        // High word must be non-zero (1<<32 ORed into Evt); low may be 1 or full 0xFFFFFFFF sample.
        var evt = dual.Parameters.Should().ContainSingle(p =>
            p.Name.Equals("Evt", StringComparison.OrdinalIgnoreCase)).Subject;
        evt.ValueExpression.Should().Match(v =>
            v.Contains("100000000", StringComparison.OrdinalIgnoreCase)
            || v.Contains("1FFFFFFFF", StringComparison.OrdinalIgnoreCase)
            || v.Contains("4294967296"));

        Directory.Delete(dir, true);
        await conn.DisposeAsync();
    }

    [Fact]
    public async Task Generate_Sequential_Dual_SetBit_Asserts_Both_Members()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tae32_dualset_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var chip = Path.Combine(dir, "tae32g58xx_chip.h");
        File.WriteAllText(chip, """
            #define FOO0_CR_EN_Msk  (0x1UL)
            #define FOO0_SR_RDY_Msk (0x2UL)
            """);
        var path = Path.Combine(dir, "tae32g58xx_ll_foo.h");
        File.WriteAllText(path, """
            #include "tae32g58xx_chip.h"
            __STATIC_INLINE void LL_FOO_EnableReady(FOO_TypeDef *FOOx)
            {
                SET_BIT(FOOx->CR, FOO0_CR_EN_Msk);
                SET_BIT(FOOx->SR, FOO0_SR_RDY_Msk);
            }
            """);

        var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var projectId = Guid.NewGuid();
        var fnId = Guid.NewGuid();

        await using (var init = new AppDbContext(options))
        {
            await init.Database.EnsureCreatedAsync();
            init.SdkProjects.Add(new SdkProject
            {
                Id = projectId, Name = "t", SdkRootPath = dir, ScanResultsPath = dir, IsActive = true
            });
            var instId = Guid.NewGuid();
            init.PeripheralInstances.Add(new PeripheralInstance
            {
                Id = instId, SdkProjectId = projectId, Name = "FOO0", ModuleName = "FOO",
                NaturalKey = "FOO0", BaseAddress = 0x40022000u
            });
            foreach (var (mem, mask, field) in new[] { ("CR", 0x1u, "EN"), ("SR", 0x2u, "RDY") })
            {
                var regId = Guid.NewGuid();
                init.RegisterDefinitions.Add(new RegisterDefinition
                {
                    Id = regId, SdkProjectId = projectId, PeripheralInstanceId = instId,
                    StructName = "FOO_Type", MemberName = mem, DefinitionFile = chip,
                    NaturalKey = $"FOO0.{mem}", AbsoluteAddress = 0x40022000u
                });
                init.RegisterFields.Add(new RegisterField
                {
                    RegisterDefinitionId = regId, Name = field, BitPosition = mask == 1 ? 0 : 1,
                    Mask = mask, NaturalKey = field
                });
            }

            init.LlFunctions.Add(new LlFunction
            {
                Id = fnId, SdkProjectId = projectId, FunctionName = "LL_FOO_EnableReady",
                PeripheralName = "FOO", ReturnType = "void",
                Parameters = "FOO_TypeDef *FOOx",
                Signature = "void LL_FOO_EnableReady(FOO_TypeDef *FOOx)",
                Form = "inline", FilePath = path,
                ParseParameters =
                [
                    new LlFunctionParameter { Name = "FOOx", Type = "FOO_TypeDef *", Position = 0 }
                ]
            });
            await init.SaveChangesAsync();
        }

        var cases = await new LlTestCaseGenerator(new SharedConnectionFactory(options)).GenerateAsync(fnId);
        var checks = cases.Where(c =>
            c.Name.Contains("enable-check", StringComparison.OrdinalIgnoreCase)
            || c.Name.Contains("write-check", StringComparison.OrdinalIgnoreCase)).ToList();
        checks.Should().NotBeEmpty();
        var dual = checks.Should().ContainSingle(c =>
            c.Assertions.Any(a => a.Kind == LlAssertionKind.RegisterValue && a.MemberName == "CR")
            && c.Assertions.Any(a => a.Kind == LlAssertionKind.RegisterValue && a.MemberName == "SR")).Subject;
        dual.Assertions.Should().Contain(a => a.MemberName == "CR" && a.ExpectedMask == 0x1u);
        dual.Assertions.Should().Contain(a => a.MemberName == "SR" && a.ExpectedMask == 0x2u && a.ExpectedHex == "0x2");

        Directory.Delete(dir, true);
        await conn.DisposeAsync();
    }

    [Fact]
    public async Task Generate_Sequential_Dual_ModifyReg_Asserts_Both_Members()
    {
        // Function-name agnostic: packed Val low2→REGA via REG_OFFSET, high2→REGB.
        var dir = Path.Combine(Path.GetTempPath(), "tae32_dualmod_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var chip = Path.Combine(dir, "tae32g58xx_chip.h");
        File.WriteAllText(chip, """
            #define FOO_COM_REGA_F0_Pos (0UL)
            #define FOO_COM_REGA_F0_Msk (0x3UL)
            """);
        var path = Path.Combine(dir, "tae32g58xx_ll_foo.h");
        File.WriteAllText(path, """
            #include "tae32g58xx_chip.h"
            #define LL_FOO_REG_OFFSET(__REG__, offset) (*((volatile uint32_t *)((uint32_t)((uint32_t)(&(__REG__)) + ((offset) << 2UL)))))
            #define LL_FOO_EVT_NUMS (10U)
            __STATIC_INLINE void LL_FOO_COM_SetPacked(FOO_TypeDef *FOOx, uint32_t Evt_x, uint32_t Val)
            {
                MODIFY_REG(LL_FOO_REG_OFFSET(FOOx->Common.REGA, (Evt_x) / 5 % 2),
                    0x3UL << (((Evt_x) % 5) * 6 + FOO_COM_REGA_F0_Pos),
                    (((Val) & 0x3UL) << (((Evt_x) % 5) * 6 + FOO_COM_REGA_F0_Pos)));
                MODIFY_REG(FOOx->Common.REGB, 0x3UL << (((Evt_x) % 10) * 2),
                    ((((Val) & 0xcUL) >> 0x2UL) << (((Evt_x) % 10) * 2)));
            }
            """);

        var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var projectId = Guid.NewGuid();
        var fnId = Guid.NewGuid();

        await using (var init = new AppDbContext(options))
        {
            await init.Database.EnsureCreatedAsync();
            init.SdkProjects.Add(new SdkProject
            {
                Id = projectId, Name = "t", SdkRootPath = dir, ScanResultsPath = dir, IsActive = true
            });
            var instId = Guid.NewGuid();
            init.PeripheralInstances.Add(new PeripheralInstance
            {
                Id = instId, SdkProjectId = projectId, Name = "FOO_COM", ModuleName = "FOO",
                NaturalKey = "FOO_COM", BaseAddress = 0x40020000u
            });
            foreach (var mem in new[] { "REGA", "REGB" })
            {
                var regId = Guid.NewGuid();
                init.RegisterDefinitions.Add(new RegisterDefinition
                {
                    Id = regId, SdkProjectId = projectId, PeripheralInstanceId = instId,
                    StructName = "FOO_COM_Type", MemberName = mem, DefinitionFile = chip,
                    NaturalKey = $"FOO_COM.{mem}", AbsoluteAddress = 0x40020000u
                });
            }

            init.LlFunctions.Add(new LlFunction
            {
                Id = fnId, SdkProjectId = projectId, FunctionName = "LL_FOO_COM_SetPacked",
                PeripheralName = "FOO", ReturnType = "void",
                Parameters = "FOO_TypeDef *FOOx, uint32_t Evt_x, uint32_t Val",
                Signature = "void LL_FOO_COM_SetPacked(FOO_TypeDef *FOOx, uint32_t Evt_x, uint32_t Val)",
                Form = "inline", FilePath = path,
                ParseParameters =
                [
                    new LlFunctionParameter { Name = "FOOx", Type = "FOO_TypeDef *", Position = 0 },
                    new LlFunctionParameter { Name = "Evt_x", Type = "uint32_t", Position = 1 },
                    new LlFunctionParameter { Name = "Val", Type = "uint32_t", Position = 2 }
                ]
            });
            await init.SaveChangesAsync();
        }

        var cases = await new LlTestCaseGenerator(new SharedConnectionFactory(options)).GenerateAsync(fnId);
        var writes = cases.Where(c => c.Name.Contains("write-check", StringComparison.OrdinalIgnoreCase)).ToList();
        writes.Should().NotBeEmpty("sequential dual MODIFY must emit write-check");

        var dual = writes.Should().ContainSingle(c =>
            c.Assertions.Any(a => a.Kind == LlAssertionKind.RegisterValue && a.MemberName == "REGA")
            && c.Assertions.Any(a => a.Kind == LlAssertionKind.RegisterValue && a.MemberName == "REGB")).Subject;

        dual.Assertions.Should().Contain(a =>
            a.MemberName == "REGA" && a.ExpectedMask == 0x3u);
        dual.Assertions.Should().Contain(a =>
            a.MemberName == "REGB" && a.ExpectedMask == 0x3u && a.ExpectedHex == "0x1");
        dual.Parameters.Should().Contain(p =>
            p.Name.Equals("Val", StringComparison.OrdinalIgnoreCase)
            && p.ValueExpression.Contains("5", StringComparison.OrdinalIgnoreCase));

        Directory.Delete(dir, true);
        await conn.DisposeAsync();
    }

    private sealed class SharedConnectionFactory : IDbContextFactory<AppDbContext>
    {
        private readonly DbContextOptions<AppDbContext> _options;
        public SharedConnectionFactory(DbContextOptions<AppDbContext> options) => _options = options;
        public AppDbContext CreateDbContext() => new(_options);
    }
}
