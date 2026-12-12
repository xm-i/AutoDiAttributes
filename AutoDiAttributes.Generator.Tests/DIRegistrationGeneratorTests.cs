using Shouldly;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// <see cref="DIRegistrationGenerator"/> の生成結果を検証するテストです。
/// </summary>
public class DIRegistrationGeneratorTests {
	/// <summary>
	/// DI 登録行の先頭部分です。
	/// </summary>
	private const string Ext = GeneratorTestHelper.ExtensionsPrefix;

	/// <summary>
	/// 成功するケースで、診断・コンパイルエラーがなく、期待する登録行だけが生成されることを確認します。
	/// </summary>
	/// <param name="result">実行結果。</param>
	/// <param name="expectedLines">期待する登録行（順序どおり）。</param>
	private static void ShouldSucceedWith(GeneratorResult result, params string[] expectedLines) {
		result.GeneratorDiagnostics.ShouldBeEmpty();
		result.CompilationErrors.ShouldBeEmpty();
		result.RegistrationLines.ShouldBe(expectedLines);
	}

	/// <summary>
	/// サービス型を指定した場合、そのサービス型で登録されることを検証します。
	/// </summary>
	[Fact]
	public void Generator_ShouldRegisterWithServiceType_WhenServiceTypeIsSpecified() {
		var result = GeneratorTestHelper.Run("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface ITestService {}
			[Inject(InjectServiceLifetime.Singleton, typeof(ITestService))]
			public class TestService : ITestService {}
			""");

		ShouldSucceedWith(result, $"{Ext}AddSingleton<global::TestNamespace.ITestService, global::TestNamespace.TestService>(services);");
	}

	/// <summary>
	/// サービス型を省略した場合、実装型自身がサービス型として登録されることを検証します。
	/// </summary>
	[Fact]
	public void Generator_ShouldUseImplementationTypeAsServiceType_WhenServiceTypeIsOmitted() {
		var result = GeneratorTestHelper.Run("""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject(InjectServiceLifetime.Scoped)]
			public class TestService {}
			""");

		ShouldSucceedWith(result, $"{Ext}AddScoped<global::TestNamespace.TestService, global::TestNamespace.TestService>(services);");
	}

	/// <summary>
	/// 基底クラスをサービス型に指定できることを検証します。
	/// </summary>
	[Fact]
	public void Generator_ShouldRegister_WhenServiceTypeIsBaseClass() {
		var result = GeneratorTestHelper.Run("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public abstract class ServiceBase {}
			[Inject(InjectServiceLifetime.Transient, typeof(ServiceBase))]
			public class TestService : ServiceBase {}
			""");

		ShouldSucceedWith(result, $"{Ext}AddTransient<global::TestNamespace.ServiceBase, global::TestNamespace.TestService>(services);");
	}

	/// <summary>
	/// 属性が存在しない場合、登録のない空のメソッドが生成され、コンパイルできることを検証します。
	/// </summary>
	[Fact]
	public void Generator_ShouldGenerateEmptyMethod_WhenAttributeIsAbsent() {
		var result = GeneratorTestHelper.Run("""
			namespace TestNamespace;
			public class TestService {}
			""");

		ShouldSucceedWith(result);
		result.GeneratedCode.ShouldNotBeNull().ShouldContain("public static class DIRegistration");
	}

	/// <summary>
	/// 属性の記述方法（短縮名・完全名・名前空間付き・global 付き）にかかわらず検出されることを検証します。
	/// </summary>
	[Fact]
	public void Generator_ShouldHandleAllAttributeNamingPatterns() {
		var result = GeneratorTestHelper.Run("""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject(InjectServiceLifetime.Singleton)] public class Service1 {}
			[InjectAttribute(InjectServiceLifetime.Singleton)] public class Service2 {}
			[AutoDiAttributes.Inject(InjectServiceLifetime.Singleton)] public class Service3 {}
			[AutoDiAttributes.InjectAttribute(InjectServiceLifetime.Singleton)] public class Service4 {}
			[global::AutoDiAttributes.Inject(InjectServiceLifetime.Singleton)] public class Service5 {}
			[global::AutoDiAttributes.InjectAttribute(InjectServiceLifetime.Singleton)] public class Service6 {}
			""");

		ShouldSucceedWith(result, [.. Enumerable.Range(1, 6).Select(i => $"{Ext}AddSingleton<global::TestNamespace.Service{i}, global::TestNamespace.Service{i}>(services);")]);
	}

	/// <summary>
	/// 1 つのクラスに複数の属性を指定した場合、それぞれの登録が記述順に生成されることを検証します。
	/// </summary>
	[Fact]
	public void Generator_ShouldGenerateRegistrationsForEachAttribute_WhenMultipleAttributesArePresent() {
		var result = GeneratorTestHelper.Run("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface ITestService {}
			[Inject(InjectServiceLifetime.Singleton, typeof(ITestService))]
			[Inject(InjectServiceLifetime.Transient)]
			public class TestService : ITestService {}
			""");

		ShouldSucceedWith(
			result,
			$"{Ext}AddSingleton<global::TestNamespace.ITestService, global::TestNamespace.TestService>(services);",
			$"{Ext}AddTransient<global::TestNamespace.TestService, global::TestNamespace.TestService>(services);");
	}

	/// <summary>
	/// partial クラスの別々の宣言に付与した属性が、重複なくすべて登録されることを検証します。
	/// </summary>
	[Fact]
	public void Generator_ShouldRegisterEachAttribute_WhenDeclaredOnPartialParts() {
		var result = GeneratorTestHelper.Run(
			"""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IA {}
			[Inject(InjectServiceLifetime.Scoped, typeof(IA))]
			public partial class TestService : IA {}
			""",
			additionalSources: """
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IB {}
			[Inject(InjectServiceLifetime.Scoped, typeof(IB))]
			public partial class TestService : IB {}
			""");

		ShouldSucceedWith(
			result,
			$"{Ext}AddScoped<global::TestNamespace.IA, global::TestNamespace.TestService>(services);",
			$"{Ext}AddScoped<global::TestNamespace.IB, global::TestNamespace.TestService>(services);");
	}

	/// <summary>
	/// internal クラス・internal なネストクラスを登録できることを検証します。
	/// </summary>
	[Fact]
	public void Generator_ShouldRegisterInternalAndNestedTypes() {
		var result = GeneratorTestHelper.Run("""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject(InjectServiceLifetime.Scoped)] internal class InternalService {}
			public class Outer { [Inject(InjectServiceLifetime.Scoped)] internal class Inner {} }
			""");

		ShouldSucceedWith(
			result,
			$"{Ext}AddScoped<global::TestNamespace.InternalService, global::TestNamespace.InternalService>(services);",
			$"{Ext}AddScoped<global::TestNamespace.Outer.Inner, global::TestNamespace.Outer.Inner>(services);");
	}

	/// <summary>
	/// 閉じたジェネリック型をサービス型に指定できることを検証します。
	/// </summary>
	[Fact]
	public void Generator_ShouldRegister_WhenServiceTypeIsClosedGeneric() {
		var result = GeneratorTestHelper.Run("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IRepository<T> {}
			[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<int>))]
			public class IntRepository : IRepository<int> {}
			""");

		ShouldSucceedWith(result, $"{Ext}AddScoped<global::TestNamespace.IRepository<int>, global::TestNamespace.IntRepository>(services);");
	}
}