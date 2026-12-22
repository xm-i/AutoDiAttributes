using System.Reflection;
using System.Runtime.Loader;

using Microsoft.Extensions.DependencyInjection;

using Shouldly;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// 生成コードを含むアセンブリを実際に読み込み、<c>AddGeneratedServices</c> を実行できる状態にしたものです。
/// </summary>
internal sealed class GeneratedAssembly : IDisposable {
	/// <summary>
	/// 読み込み先のコンテキストです。破棄時にアンロードします。
	/// </summary>
	private readonly AssemblyLoadContext _context;

	/// <summary>
	/// 読み込んだアセンブリを取得します。
	/// </summary>
	public Assembly Assembly {
		get;
	}

	/// <summary>
	/// 生成されたメソッドで登録を済ませたサービスコレクションを取得します。
	/// </summary>
	public ServiceCollection Services {
		get;
	} = [];

	/// <summary>
	/// アセンブリを読み込み、登録メソッドを実行します。
	/// </summary>
	/// <param name="context">読み込み先のコンテキスト。</param>
	/// <param name="stream">アセンブリの内容。</param>
	private GeneratedAssembly(AssemblyLoadContext context, Stream stream) {
		this._context = context;
		this.Assembly = context.LoadFromStream(stream);
		var method = this.Assembly.GetTypes().Single(t => t.Name == "DIRegistration").GetMethod("AddGeneratedServices", BindingFlags.Public | BindingFlags.Static)!;
		method.Invoke(null, [this.Services]).ShouldBeSameAs(this.Services);
	}

	/// <summary>
	/// ソースコードにジェネレーターを適用してコンパイルし、読み込みます。
	/// </summary>
	/// <param name="source">テスト対象のソースコード。</param>
	/// <returns>読み込んだアセンブリ。</returns>
	public static GeneratedAssembly Load(string source) {
		var result = GeneratorTestHelper.Run(source);
		result.GeneratorDiagnostics.ShouldBeEmpty();
		result.CompilationErrors.ShouldBeEmpty();
		using var stream = new MemoryStream();
		result.OutputCompilation.Emit(stream).Success.ShouldBeTrue();
		stream.Position = 0;
		return new(new AssemblyLoadContext(nameof(GeneratedAssembly), isCollectible: true), stream);
	}

	/// <summary>
	/// メタデータ名から型を取得します。
	/// </summary>
	/// <param name="metadataName">型のメタデータ名。</param>
	/// <returns>型。</returns>
	public Type GetType(string metadataName) {
		return this.Assembly.GetType(metadataName, throwOnError: true)!;
	}

	/// <inheritdoc/>
	public void Dispose() {
		this._context.Unload();
	}
}