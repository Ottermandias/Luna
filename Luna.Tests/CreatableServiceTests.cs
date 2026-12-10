using System.Collections.Immutable;
using Luna.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Luna.Tests;

public class CreatableServiceTests
{
    [Theory]
    [InlineData("public static Service Create() => new();", false)]
    [InlineData("public static Service Create(object dependency, int value) => new();", false)]
    [InlineData("", true)]
    [InlineData("private static Service Create() => new();", true)]
    [InlineData("public Service Create() => new();", true)]
    [InlineData("public static object Create() => new();", true)]
    [InlineData("public static Service Create<T>() => new();", true)]
    [InlineData("public static Service Create() => new(); public static Service Create(int x) => new();", true)]
    [InlineData("public static Service Create(ref int x) => new();", true)]
    [InlineData("public static Service Create(in int x) => new();", true)]
    [InlineData("public static Service Create(out int x) { x = 0; return new(); }", true)]
    [InlineData("public static unsafe Service Create(int* x) => new();", true)]
    [InlineData("public static Service Create(Dependency x) => new();", true)]
    public async Task ValidateFactory(string members, bool invalid)
    {
        var diagnostics = await Analyze($$"""
            namespace Luna
            {
                public interface ICreatableService { }
            }
            public ref struct Dependency { }
            public class Service : Luna.ICreatableService
            {
                {{members}}
            }
            """);

        if (invalid)
        {
            var diagnostic = Assert.Single(diagnostics);
            Assert.Equal("Luna05", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        }
        else
        {
            Assert.Empty(diagnostics);
        }
    }

    [Fact]
    public async Task IgnoreMarkerAndUnrelatedMarkers()
        => Assert.Empty(await Analyze("""
            namespace Luna { public interface ICreatableService { } }
            namespace Other
            {
                public interface ICreatableService { }
                public class Service : ICreatableService { }
            }
            """));

    [Theory]
    [InlineData("interface", "public static Service Create(object dependency) => null;", false)]
    [InlineData("abstract class", "public static Service Create(object dependency) => null;", false)]
    [InlineData("interface", "", true)]
    [InlineData("abstract class", "", true)]
    [InlineData("interface", "public static abstract Service Create();", true)]
    [InlineData("interface", "public static Service Create<T>() => null;", true)]
    [InlineData("interface", "public static object Create() => null;", true)]
    [InlineData("interface", "public static Service Create() => null; public static Service Create(int x) => null;", true)]
    public async Task ValidateInterfaceAndAbstractFactory(string declaration, string members, bool invalid)
    {
        var diagnostics = await Analyze($$"""
            namespace Luna { public interface ICreatableService { } }
            public {{declaration}} Service : Luna.ICreatableService
            {
                {{members}}
            }
            """);

        if (invalid)
            Assert.Equal("Luna05", Assert.Single(diagnostics).Id);
        else
            Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task ValidateInheritedMarkerOnConcreteType()
    {
        var diagnostics = await Analyze("""
            namespace Luna { public interface ICreatableService { } }
            public abstract class Base : Luna.ICreatableService
            {
                public static Base Create() => null;
            }
            public class Service : Base { }
            """);
        Assert.Equal("Luna05", Assert.Single(diagnostics).Id);
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string source)
    {
        var compilation = CSharpCompilation.Create("Tests",
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview))],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Error));
        return await compilation.WithAnalyzers([new CreatableServiceRule()]).GetAnalyzerDiagnosticsAsync();
    }
}
