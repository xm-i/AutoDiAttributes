using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// ジェネレーターを実行した結果です。
/// </summary>
/// <param name="Driver">実行後のドライバー（キャッシュ検証で再実行する場合に使う）。</param>
/// <param name="InputCompilation">ジェネレーター実行前のコンパイル。</param>
/// <param name="OutputCompilation">生成コードを含むコンパイル。</param>
/// <param name="GeneratorDiagnostics">ジェネレーターが報告した診断。</param>
internal sealed record GeneratorResult(GeneratorDriver Driver, Compilation InputCompilation, Compilation OutputCompilation, ImmutableArray<Diagnostic> GeneratorDiagnostics) {
	/// <summary>
	/// 生成されたコードを取得します。生成されていない場合は <see langword="null"/>。
	/// </summary>
	public string? GeneratedCode {
		get {
			var trees = this.Driver.GetRunResult().GeneratedTrees;
			return trees.Length == 0 ? null : trees[0].GetText().ToString();
		}
	}

	/// <summary>
	/// 生成コードを含めたコンパイル結果のエラーを取得します。
	/// </summary>
	public ImmutableArray<Diagnostic> CompilationErrors {
		get {
			return [.. this.OutputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error)];
		}
	}

	/// <summary>
	/// 生成ファイル（<c>*.g.cs</c>）の中で発生した、警告以上のコンパイラー診断を取得します。
	/// </summary>
	public ImmutableArray<Diagnostic> GeneratedFileDiagnostics {
		get {
			return [.. this.OutputCompilation.GetDiagnostics()
				.Where(d => d.Severity >= DiagnosticSeverity.Warning)
				.Where(d => d.Location.SourceTree?.FilePath.EndsWith(".g.cs", StringComparison.Ordinal) == true)];
		}
	}

	/// <summary>
	/// 生成コードから DI 登録の行だけを、前後の空白を除いて取得します。
	/// </summary>
	public ImmutableArray<string> RegistrationLines {
		get {
			return [.. (this.GeneratedCode ?? string.Empty)
				.Split('\n')
				.Select(l => l.Trim())
				.Where(l => l.StartsWith(GeneratorTestHelper.ExtensionsPrefix, StringComparison.Ordinal))];
		}
	}
}

/// <summary>
/// ジェネレーターのテスト用ヘルパーです。
/// </summary>
internal static class GeneratorTestHelper {
	/// <summary>
	/// 生成コードで DI 登録に使う拡張メソッドクラスの完全修飾名（末尾のドット付き）です。
	/// </summary>
	public const string ExtensionsPrefix = "global::Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.";

	/// <summary>
	/// 本物の属性ライブラリと実行環境のアセンブリを参照するメタデータ参照の一覧です（DI 関連を除く）。
	/// </summary>
	private static readonly ImmutableArray<MetadataReference> BaseReferences = CreateBaseReferences();

	/// <summary>
	/// ソースコードに対してジェネレーターを実行します。
	/// </summary>
	/// <param name="source">テスト対象のソースコード。</param>
	/// <param name="assemblyName">コンパイルのアセンブリ名。</param>
	/// <param name="referenceDependencyInjection">DI ライブラリを参照するかどうか。</param>
	/// <param name="parseOptions">構文解析のオプション（言語バージョンなど）。</param>
	/// <param name="compilationOptions">コンパイルのオプション（警告レベルなど）。</param>
	/// <param name="additionalSources">追加のソースコード。</param>
	/// <returns>実行結果。</returns>
	public static GeneratorResult Run(
		string source,
		string? assemblyName = "TestAssembly",
		bool referenceDependencyInjection = true,
		CSharpParseOptions? parseOptions = null,
		CSharpCompilationOptions? compilationOptions = null,
		params string[] additionalSources) {
		var compilation = CreateCompilation([source, .. additionalSources], assemblyName, referenceDependencyInjection, parseOptions, compilationOptions);
		GeneratorDriver driver = CSharpGeneratorDriver.Create(
			[new DIRegistrationGenerator().AsSourceGenerator()],
			parseOptions: parseOptions,
			driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
		driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diagnostics);
		return new(driver, compilation, outputCompilation, diagnostics);
	}

	/// <summary>
	/// テスト用のコンパイルを作成します。
	/// </summary>
	/// <param name="sources">ソースコード。</param>
	/// <param name="assemblyName">アセンブリ名。</param>
	/// <param name="referenceDependencyInjection">DI ライブラリを参照するかどうか。</param>
	/// <param name="parseOptions">構文解析のオプション。</param>
	/// <param name="compilationOptions">コンパイルのオプション。</param>
	/// <returns>コンパイル。</returns>
	public static CSharpCompilation CreateCompilation(
		IEnumerable<string> sources,
		string? assemblyName = "TestAssembly",
		bool referenceDependencyInjection = true,
		CSharpParseOptions? parseOptions = null,
		CSharpCompilationOptions? compilationOptions = null) {
		var references = referenceDependencyInjection
			? BaseReferences.AddRange(
				MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location),
				MetadataReference.CreateFromFile(typeof(ServiceProvider).Assembly.Location))
			: BaseReferences;
		return CSharpCompilation.Create(
			assemblyName,
			sources.Select(s => CSharpSyntaxTree.ParseText(s, parseOptions, path: $"{Guid.NewGuid():N}.cs")),
			references,
			compilationOptions ?? new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
	}

	/// <summary>
	/// 実行環境のアセンブリ（DI 関連を除く）と属性ライブラリのメタデータ参照を作成します。
	/// </summary>
	/// <returns>メタデータ参照の一覧。</returns>
	private static ImmutableArray<MetadataReference> CreateBaseReferences() {
		var paths = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
			.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
			.Where(p => !Path.GetFileName(p).StartsWith("Microsoft.Extensions.DependencyInjection", StringComparison.OrdinalIgnoreCase))
			.Where(p => !Path.GetFileName(p).StartsWith("AutoDiAttributes", StringComparison.OrdinalIgnoreCase))
			.Append(typeof(InjectAttribute).Assembly.Location)
			.Distinct();
		return [.. paths.Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))];
	}
}