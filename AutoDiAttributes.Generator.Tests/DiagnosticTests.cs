using Microsoft.CodeAnalysis;

using Shouldly;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// 誤った使い方に対してジェネレーターが診断を報告することを検証するテストです。
/// </summary>
public class DiagnosticTests {
	/// <summary>
	/// 指定した ID の診断だけが 1 件報告され、該当する登録が出力されず、生成コードはコンパイルできることを確認します。
	/// </summary>
	/// <param name="source">テスト対象のソースコード。</param>
	/// <param name="expectedId">期待する診断 ID。</param>
	/// <returns>報告された診断。</returns>
	private static Diagnostic ShouldReportOnly(string source, string expectedId) {
		var result = GeneratorTestHelper.Run(source);
		var diagnostic = result.GeneratorDiagnostics.ShouldHaveSingleItem();
		diagnostic.Id.ShouldBe(expectedId);
		diagnostic.Severity.ShouldBe(DiagnosticSeverity.Error);
		result.RegistrationLines.ShouldBeEmpty();
		// 生成ファイル側にエラーを出さないこと（ユーザーのコード側のエラーのみ）
		result.CompilationErrors.ShouldNotContain(d => d.Location.SourceTree != null && d.Location.SourceTree.FilePath.EndsWith(".g.cs", StringComparison.Ordinal));
		return diagnostic;
	}

	/// <summary>
	/// サービス型を実装していない場合に ADI001 が属性の位置に報告されることを検証します。
	/// </summary>
	[Fact]
	public void ShouldReportADI001_WhenServiceTypeIsNotImplemented() {
		var diagnostic = ShouldReportOnly("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface ITestService {}
			[Inject(InjectServiceLifetime.Scoped, typeof(ITestService))]
			public class TestService {}
			""", "ADI001");

		diagnostic.Location.GetLineSpan().StartLinePosition.Line.ShouldBe(3);
		diagnostic.GetMessage().ShouldContain("TestNamespace.ITestService");
	}

	/// <summary>
	/// 不正なライフタイムの場合に ADI002 が報告されることを検証します。
	/// </summary>
	[Fact]
	public void ShouldReportADI002_WhenLifetimeIsInvalid() {
		ShouldReportOnly("""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject((InjectServiceLifetime)99)]
			public class TestService {}
			""", "ADI002");
	}

	/// <summary>
	/// abstract / static クラスの場合に ADI003 が報告されることを検証します。
	/// </summary>
	/// <param name="modifier">クラスの修飾子。</param>
	[Theory]
	[InlineData("abstract")]
	[InlineData("static")]
	public void ShouldReportADI003_WhenTypeIsNotInstantiable(string modifier) {
		ShouldReportOnly($$"""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject(InjectServiceLifetime.Scoped)]
			public {{modifier}} class TestService {}
			""", "ADI003");
	}

	/// <summary>
	/// 生成コードからアクセスできない型の場合に ADI004 が報告されることを検証します。
	/// </summary>
	/// <param name="declaration">型の宣言。</param>
	[Theory]
	[InlineData("public class Outer { [Inject(InjectServiceLifetime.Scoped)] private class Inner {} }")]
	[InlineData("public class Outer { [Inject(InjectServiceLifetime.Scoped)] protected class Inner {} }")]
	[InlineData("public class Outer { private class Middle { [Inject(InjectServiceLifetime.Scoped)] public class Inner {} } }")]
	[InlineData("[Inject(InjectServiceLifetime.Scoped)] file class Local {}")]
	public void ShouldReportADI004_WhenTypeIsInaccessible(string declaration) {
		ShouldReportOnly($$"""
			using AutoDiAttributes;
			namespace TestNamespace;
			{{declaration}}
			""", "ADI004");
	}

	/// <summary>
	/// クラス・インターフェイス以外をサービス型に指定した場合に ADI005 が報告されることを検証します。
	/// </summary>
	/// <param name="serviceType">サービス型。</param>
	[Theory]
	[InlineData("int[]")]
	[InlineData("int")]
	public void ShouldReportADI005_WhenServiceTypeIsInvalid(string serviceType) {
		ShouldReportOnly($$"""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject(InjectServiceLifetime.Scoped, typeof({{serviceType}}))]
			public class TestService {}
			""", "ADI005");
	}

	/// <summary>
	/// ジェネリック型の組み合わせが解決できない場合に ADI006 が報告されることを検証します。
	/// </summary>
	/// <param name="declaration">型の宣言。</param>
	[Theory]
	// 非ジェネリックな実装型にオープンジェネリックを指定
	[InlineData("[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<>))] public class Repository : IRepository<int> {}")]
	// ジェネリックな実装型に閉じたジェネリックを指定
	[InlineData("[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<int>))] public class Repository<T> : IRepository<int> {}")]
	// 型パラメーターの順序が異なる
	[InlineData("[Inject(InjectServiceLifetime.Scoped, typeof(IMap<,>))] public class Map<TKey, TValue> : IMap<TValue, TKey> {}")]
	// オープンジェネリックを実装していない
	[InlineData("[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<>))] public class Repository<T> {}")]
	// ジェネリック型の内側にネストされた型
	[InlineData("public class Outer<T> { [Inject(InjectServiceLifetime.Scoped)] public class Inner {} }")]
	public void ShouldReportADI006_WhenGenericTypesAreIncompatible(string declaration) {
		ShouldReportOnly($$"""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IRepository<T> {}
			public interface IMap<TKey, TValue> {}
			{{declaration}}
			""", "ADI006");
	}

	/// <summary>
	/// エラーのある属性があっても、同じクラスの正しい属性は登録されることを検証します。
	/// </summary>
	[Fact]
	public void ShouldRegisterValidAttributes_WhenOtherAttributeHasError() {
		var result = GeneratorTestHelper.Run("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IA {}
			public interface IB {}
			[Inject(InjectServiceLifetime.Scoped, typeof(IA))]
			[Inject(InjectServiceLifetime.Scoped, typeof(IB))]
			public class TestService : IA {}
			""");

		result.GeneratorDiagnostics.ShouldHaveSingleItem().Id.ShouldBe("ADI001");
		result.RegistrationLines.ShouldBe([$"{GeneratorTestHelper.ExtensionsPrefix}AddScoped<global::TestNamespace.IA, global::TestNamespace.TestService>(services);"]);
	}

	/// <summary>
	/// DI ライブラリを参照していない場合、属性が使われていれば ADI007 を報告し、コードは生成しないことを検証します。
	/// </summary>
	[Fact]
	public void ShouldReportADI007_WhenDependencyInjectionIsNotReferenced() {
		var result = GeneratorTestHelper.Run(
			"""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject(InjectServiceLifetime.Scoped)] public class TestService {}
			""",
			referenceDependencyInjection: false);

		result.GeneratorDiagnostics.ShouldHaveSingleItem().Id.ShouldBe("ADI007");
		result.GeneratedCode.ShouldBeNull();
		result.CompilationErrors.ShouldBeEmpty();
	}

	/// <summary>
	/// DI ライブラリを参照しておらず属性も使われていない場合は、何も報告・生成しないことを検証します。
	/// </summary>
	[Fact]
	public void ShouldDoNothing_WhenDependencyInjectionIsNotReferencedAndAttributeIsAbsent() {
		var result = GeneratorTestHelper.Run("namespace TestNamespace; public class TestService {}", referenceDependencyInjection: false);

		result.GeneratorDiagnostics.ShouldBeEmpty();
		result.GeneratedCode.ShouldBeNull();
		result.CompilationErrors.ShouldBeEmpty();
	}
}