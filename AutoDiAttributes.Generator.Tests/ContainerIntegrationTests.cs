using Microsoft.Extensions.DependencyInjection;

using Shouldly;

namespace AutoDiAttributes.Generator.Tests;

/// <summary>
/// 生成コードを実際の DI コンテナで動かし、利用者から見た挙動を検証するテストです。
/// </summary>
public class ContainerIntegrationTests {
	/// <summary>
	/// 起動時の検証をすべて有効にしたコンテナのオプションです。
	/// </summary>
	private static readonly ServiceProviderOptions StrictOptions = new() { ValidateOnBuild = true, ValidateScopes = true };

	/// <summary>
	/// 3 種類のライフタイムが、同一スコープ内・スコープ間で期待どおりに振る舞うことを検証します。
	/// </summary>
	/// <param name="lifetime">指定するライフタイム。</param>
	/// <param name="sameInScope">同一スコープ内で同じインスタンスになるか。</param>
	/// <param name="sameAcrossScopes">別スコープでも同じインスタンスになるか。</param>
	[Theory]
	[InlineData("Transient", false, false)]
	[InlineData("Scoped", true, false)]
	[InlineData("Singleton", true, true)]
	public void Lifetime_ShouldBehaveAsSpecified(string lifetime, bool sameInScope, bool sameAcrossScopes) {
		using var generated = GeneratedAssembly.Load($$"""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IService {}
			[Inject(InjectServiceLifetime.{{lifetime}}, typeof(IService))]
			public class Service : IService {}
			""");
		using var provider = generated.Services.BuildServiceProvider(StrictOptions);
		using var scope1 = provider.CreateScope();
		using var scope2 = provider.CreateScope();
		var type = generated.GetType("TestNamespace.IService");

		var first = scope1.ServiceProvider.GetRequiredService(type);

		ReferenceEquals(first, scope1.ServiceProvider.GetRequiredService(type)).ShouldBe(sameInScope);
		ReferenceEquals(first, scope2.ServiceProvider.GetRequiredService(type)).ShouldBe(sameAcrossScopes);
	}

	/// <summary>
	/// 生成された登録どうしのコンストラクター注入が、起動時の検証を有効にしても解決できることを検証します。
	/// </summary>
	[Fact]
	public void Dependencies_ShouldBeInjectedBetweenGeneratedServices() {
		using var generated = GeneratedAssembly.Load("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IRepository<T> {}
			[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<>))]
			internal class Repository<T> : IRepository<T> {}
			[Inject(InjectServiceLifetime.Singleton)]
			public record Settings;
			[Inject(InjectServiceLifetime.Scoped)]
			public class Consumer(IRepository<string> repository, Settings settings) {
				public object Repository => repository;
				public object Settings => settings;
			}
			""");
		using var provider = generated.Services.BuildServiceProvider(StrictOptions);
		using var scope = provider.CreateScope();
		var consumerType = generated.GetType("TestNamespace.Consumer");

		var consumer = scope.ServiceProvider.GetRequiredService(consumerType);

		consumerType.GetProperty("Repository")!.GetValue(consumer).ShouldBeOfType(generated.GetType("TestNamespace.Repository`1").MakeGenericType(typeof(string)));
		consumerType.GetProperty("Settings")!.GetValue(consumer).ShouldBeSameAs(provider.GetRequiredService(generated.GetType("TestNamespace.Settings")));
	}

	/// <summary>
	/// 同じサービス型の実装が複数ある場合、すべてが宣言順に列挙できることを検証します。
	/// </summary>
	[Fact]
	public void MultipleImplementations_ShouldBeEnumeratedInDeclarationOrder() {
		using var generated = GeneratedAssembly.Load("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IPlugin {}
			[Inject(InjectServiceLifetime.Singleton, typeof(IPlugin))] public class First : IPlugin {}
			[Inject(InjectServiceLifetime.Singleton, typeof(IPlugin))] public class Second : IPlugin {}
			[Inject(InjectServiceLifetime.Singleton, typeof(IPlugin))] public class Third : IPlugin {}
			""");
		using var provider = generated.Services.BuildServiceProvider(StrictOptions);

		provider.GetServices(generated.GetType("TestNamespace.IPlugin")).Select(p => p!.GetType().Name).ShouldBe(["First", "Second", "Third"]);
	}

	/// <summary>
	/// 1 つの実装を複数のサービス型で Singleton 登録した場合、サービス型ごとに別のインスタンスになることを検証します。
	/// </summary>
	[Fact]
	public void MultipleServiceTypes_ShouldNotShareSingletonInstance() {
		using var generated = GeneratedAssembly.Load("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IA {}
			public interface IB {}
			[Inject(InjectServiceLifetime.Singleton, typeof(IA))]
			[Inject(InjectServiceLifetime.Singleton, typeof(IB))]
			public class Service : IA, IB {}
			""");
		using var provider = generated.Services.BuildServiceProvider(StrictOptions);

		var a = provider.GetRequiredService(generated.GetType("TestNamespace.IA"));
		var b = provider.GetRequiredService(generated.GetType("TestNamespace.IB"));

		a.ShouldNotBeSameAs(b);
		a.GetType().ShouldBe(b.GetType());
	}

	/// <summary>
	/// 型制約付き・複数の型パラメーターを持つオープンジェネリックが、制約を満たす型で解決できることを検証します。
	/// </summary>
	[Fact]
	public void OpenGeneric_ShouldResolve_WhenItHasConstraintsAndMultipleParameters() {
		using var generated = GeneratedAssembly.Load("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public interface IMap<TKey, TValue> {}
			public abstract class MapBase<TKey, TValue> : IMap<TKey, TValue> {}
			[Inject(InjectServiceLifetime.Scoped, typeof(IMap<,>))]
			[Inject(InjectServiceLifetime.Scoped, typeof(MapBase<,>))]
			public class Map<TKey, TValue> : MapBase<TKey, TValue> where TKey : struct where TValue : class, new() {}
			""");
		using var provider = generated.Services.BuildServiceProvider(StrictOptions);
		using var scope = provider.CreateScope();
		var implementation = generated.GetType("TestNamespace.Map`2").MakeGenericType(typeof(int), typeof(object));

		foreach (var name in new[] { "TestNamespace.IMap`2", "TestNamespace.MapBase`2" }) {
			var service = generated.GetType(name).MakeGenericType(typeof(int), typeof(object));
			scope.ServiceProvider.GetRequiredService(service).ShouldBeOfType(implementation);
		}
	}

	/// <summary>
	/// 登録の内容（件数・順序・ライフタイム）が、属性の指定と一致することを検証します。
	/// </summary>
	[Fact]
	public void Descriptors_ShouldMatchAttributes() {
		using var generated = GeneratedAssembly.Load("""
			using AutoDiAttributes;
			namespace TestNamespace;
			[Inject(InjectServiceLifetime.Transient)] public class A {}
			[Inject(InjectServiceLifetime.Scoped)] public class B {}
			[Inject(InjectServiceLifetime.Singleton)] public class C {}
			[Inject(InjectServiceLifetime.Scoped)] public class D<T> {}
			""");

		generated.Services.Select(d => (d.ServiceType.Name, d.ImplementationType!.Name, d.Lifetime)).ShouldBe([
			("A", "A", ServiceLifetime.Transient),
			("B", "B", ServiceLifetime.Scoped),
			("C", "C", ServiceLifetime.Singleton),
			("D`1", "D`1", ServiceLifetime.Scoped)
		]);
	}

	/// <summary>
	/// 変性によって変換できるサービス型で登録し、実際に解決できることを検証します。
	/// </summary>
	[Fact]
	public void VariantServiceType_ShouldResolve() {
		using var generated = GeneratedAssembly.Load("""
			using AutoDiAttributes;
			namespace TestNamespace;
			public class Animal {}
			public class Dog : Animal {}
			public interface IHandler<in T> {}
			[Inject(InjectServiceLifetime.Scoped, typeof(IHandler<Dog>))]
			public class AnimalHandler : IHandler<Animal> {}
			""");
		using var provider = generated.Services.BuildServiceProvider(StrictOptions);
		using var scope = provider.CreateScope();
		var service = generated.GetType("TestNamespace.IHandler`1").MakeGenericType(generated.GetType("TestNamespace.Dog"));

		scope.ServiceProvider.GetRequiredService(service).ShouldBeOfType(generated.GetType("TestNamespace.AnimalHandler"));
	}
}