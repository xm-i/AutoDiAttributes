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
	// 型パラメーターの個数が異なる
	[InlineData("[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<>))] public class Repository<T, TExtra> : IRepository<T> {}")]
	// ジェネリックな実装型に非ジェネリックなサービス型を指定
	[InlineData("public interface IService {} [Inject(InjectServiceLifetime.Scoped, typeof(IService))] public class Service<T> : IService {}")]
	// オープンジェネリックを実装していない
	[InlineData("[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<>))] public class Repository<T> {}")]
	// ジェネリック型の内側にネストされたサービス型（実行時に型引数の個数が合わない）
	[InlineData("public class Outer<T> { public interface IService<U> {} } [Inject(InjectServiceLifetime.Scoped, typeof(Outer<>.IService<>))] public class Service<T> : Outer<T>.IService<T> {}")]
	[InlineData("public class Outer<T> { public interface IService<U> {} } [Inject(InjectServiceLifetime.Scoped, typeof(Outer<>.IService<>))] public class Service<T> : Outer<int>.IService<T> {}")]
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

	/// <summary>
	/// 範囲外のライフタイムが、境界の値も含めて ADI002 になり、メッセージに値が入ることを検証します。
	/// </summary>
	/// <param name="value">ライフタイムの値。</param>
	[Theory]
	[InlineData("-1")]
	[InlineData("3")]
	[InlineData("2147483647")]
	[InlineData("-2147483648")]
	public void ShouldReportADI002_WhenLifetimeIsOutOfRange(string value) {
		ShouldReportOnly($$"""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject((InjectServiceLifetime)({{value}}))]
			public class TestService {}
			""", "ADI002").GetMessage().ShouldContain($"'{value}'");
	}

	/// <summary>
	/// 列挙型・デリゲート・多次元配列・<see langword="null"/> をサービス型に指定した場合に ADI005 が報告されることを検証します。
	/// </summary>
	/// <param name="argument">サービス型の引数。</param>
	[Theory]
	[InlineData("typeof(System.DayOfWeek)")]
	[InlineData("typeof(System.Action)")]
	[InlineData("typeof(string[,])")]
	[InlineData("typeof(void)")]
	[InlineData("typeof(System.Span<int>)")]
	[InlineData("null")]
	public void ShouldReportADI005_WhenServiceTypeIsNotClassOrInterface(string argument) {
		ShouldReportOnly($$"""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject(InjectServiceLifetime.Scoped, {{argument}})]
			public class TestService {}
			""", "ADI005");
	}

	/// <summary>
	/// abstract な record や、abstract クラスの partial 宣言でも ADI003 が属性の位置に報告されることを検証します。
	/// </summary>
	[Fact]
	public void ShouldReportADI003_ForAbstractRecordAndPartialClass() {
		ShouldReportOnly("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public abstract partial record TestService;
			[Inject(InjectServiceLifetime.Scoped)]
			partial record TestService;
			""", "ADI003").Location.GetLineSpan().StartLinePosition.Line.ShouldBe(3);
	}

	/// <summary>
	/// 型そのものに問題がある場合、属性が複数あっても診断は 1 件だけであることを検証します。
	/// </summary>
	[Fact]
	public void ShouldReportTypeErrorOnce_WhenTypeHasMultipleAttributes() {
		ShouldReportOnly("""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject(InjectServiceLifetime.Scoped)]
			[Inject((InjectServiceLifetime)99)]
			public abstract class TestService {}
			""", "ADI003");
	}

	/// <summary>
	/// 問題のある属性が複数ある場合、それぞれの位置に診断が報告されることを検証します。
	/// </summary>
	[Fact]
	public void ShouldReportEachAttributeError_AtItsOwnLocation() {
		var result = GeneratorTestHelper.Run("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IA {}
			[Inject((InjectServiceLifetime)99)]
			[Inject(InjectServiceLifetime.Scoped, typeof(int))]
			[Inject(InjectServiceLifetime.Scoped, typeof(IA))]
			public class TestService {}
			""");

		result.GeneratorDiagnostics.Select(d => (d.Id, d.Location.GetLineSpan().StartLinePosition.Line))
			.ShouldBe([("ADI002", 3), ("ADI005", 4), ("ADI001", 5)], ignoreOrder: true);
	}

	/// <summary>
	/// ユーザー定義の暗黙変換があるだけの型は、実装しているとみなさず ADI001 になることを検証します。
	/// </summary>
	[Fact]
	public void ShouldReportADI001_WhenOnlyUserDefinedConversionExists() {
		ShouldReportOnly("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public class Other {}
			[Inject(InjectServiceLifetime.Scoped, typeof(Other))]
			public class TestService { public static implicit operator Other(TestService s) => new(); }
			""", "ADI001");
	}

	/// <summary>
	/// 属性の引数や対象が誤っていてコンパイラーがエラーを出す場合、ジェネレーターは重ねて報告せず、例外も出さないことを検証します。
	/// </summary>
	/// <param name="declaration">型の宣言。</param>
	[Theory]
	[InlineData("[Inject] public class TestService {}")]
	[InlineData("[Inject(\"Scoped\")] public class TestService {}")]
	[InlineData("[Inject(InjectServiceLifetime.Missing)] public class TestService {}")]
	[InlineData("[Inject(InjectServiceLifetime.Scoped)] public struct TestService {}")]
	[InlineData("[Inject(InjectServiceLifetime.Scoped)] public record struct TestService;")]
	[InlineData("[Inject(InjectServiceLifetime.Scoped)] public interface ITestService {}")]
	[InlineData("[Inject(InjectServiceLifetime.Scoped)] public class")]
	public void ShouldLeaveErrorToCompiler_WhenCodeIsInvalid(string declaration) {
		var result = GeneratorTestHelper.Run($"using AutoDiAttributes; namespace TestNamespace; {declaration}");

		result.Driver.GetRunResult().Results.Single().Exception.ShouldBeNull();
		result.GeneratorDiagnostics.ShouldBeEmpty();
		result.CompilationErrors.ShouldNotBeEmpty();
	}

	/// <summary>
	/// DI ライブラリを参照していなくても、属性の誤りは個別の診断として報告されることを検証します。
	/// </summary>
	[Fact]
	public void ShouldReportUsageError_WhenDependencyInjectionIsNotReferenced() {
		var result = GeneratorTestHelper.Run(
			"""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject(InjectServiceLifetime.Scoped)] public abstract class TestService {}
			""",
			referenceDependencyInjection: false);

		result.GeneratorDiagnostics.ShouldHaveSingleItem().Id.ShouldBe("ADI003");
		result.GeneratedCode.ShouldBeNull();
	}

	/// <summary>
	/// サービス型やその型引数が生成コードからアクセスできない場合に ADI004 が報告されることを検証します。
	/// </summary>
	/// <param name="declaration">型の宣言。</param>
	[Theory]
	[InlineData("public class Outer { private interface IService {} [Inject(InjectServiceLifetime.Scoped, typeof(IService))] internal class Service : IService {} }")]
	[InlineData("public class Outer { protected interface IService {} [Inject(InjectServiceLifetime.Scoped, typeof(IService))] internal class Service : IService {} }")]
	[InlineData("file interface IService {} [Inject(InjectServiceLifetime.Scoped, typeof(IService))] internal class Service : IService {}")]
	[InlineData("public class Outer { private class Entity {} [Inject(InjectServiceLifetime.Scoped, typeof(IRepository<Entity>))] internal class Service : IRepository<Entity> {} }")]
	[InlineData("public class Outer { private class Entity {} [Inject(InjectServiceLifetime.Scoped, typeof(IRepository<Entity[]>))] internal class Service : IRepository<Entity[]> {} }")]
	[InlineData("file class Entity {} [Inject(InjectServiceLifetime.Scoped, typeof(IRepository<IRepository<Entity>[]>))] internal class Service : IRepository<IRepository<Entity>[]> {}")]
	[InlineData("public class Outer { private interface IService<T> {} [Inject(InjectServiceLifetime.Scoped, typeof(IService<>))] internal class Service<T> : IService<T> {} }")]
	public void ShouldReportADI004_WhenServiceTypeIsInaccessible(string declaration) {
		ShouldReportOnly($$"""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IRepository<T> {}
			{{declaration}}
			""", "ADI004");
	}

	/// <summary>
	/// サービス型やその型引数が存在しない場合、コンパイラーのエラーだけに任せ、診断も壊れた登録も出さないことを検証します。
	/// </summary>
	/// <param name="declaration">型の宣言。</param>
	[Theory]
	[InlineData("[Inject(InjectServiceLifetime.Scoped, typeof(IMissing))] public class TestService {}")]
	[InlineData("[Inject(InjectServiceLifetime.Scoped, typeof(IMissing<>))] public class TestService<T> {}")]
	[InlineData("[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<Missing>))] public class TestService : IRepository<Missing> {}")]
	[InlineData("[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<Missing[]>))] public class TestService : IRepository<Missing[]> {}")]
	public void ShouldLeaveErrorToCompiler_WhenServiceTypeDoesNotExist(string declaration) {
		var result = GeneratorTestHelper.Run($"using AutoDiAttributes; namespace TestNamespace; public interface IRepository<T> {{}} {declaration}");

		result.GeneratorDiagnostics.ShouldBeEmpty();
		result.RegistrationLines.ShouldBeEmpty();
		result.CompilationErrors.ShouldNotBeEmpty();
		result.GeneratedFileDiagnostics.ShouldBeEmpty();
	}
}