using AutoDiAttributes;

using ConsumerSample;

using Microsoft.Extensions.DependencyInjection;

// 生成された AddGeneratedServices で登録し、期待どおりに解決できるか確認する
using var provider = new ServiceCollection().AddGeneratedServices().BuildServiceProvider();

var clock = provider.GetRequiredService<IClock>();
if (!ReferenceEquals(clock, provider.GetRequiredService<IClock>())) {
	throw new InvalidOperationException("IClock が Singleton として登録されていません。");
}

var repository = provider.GetRequiredService<IRepository<int>>();
if (repository is not Repository<int>) {
	throw new InvalidOperationException("IRepository<> がオープンジェネリックとして登録されていません。");
}

Console.WriteLine("ConsumerSample: OK");

namespace ConsumerSample {
	/// <summary>
	/// 時刻を提供するサービスです。
	/// </summary>
	public interface IClock {
	}

	/// <summary>
	/// <see cref="IClock"/> の実装です。Singleton として登録されます。
	/// </summary>
	[Inject(InjectServiceLifetime.Singleton, typeof(IClock))]
	public class Clock : IClock {
	}

	/// <summary>
	/// リポジトリです。
	/// </summary>
	/// <typeparam name="T">エンティティの型。</typeparam>
	public interface IRepository<T> {
	}

	/// <summary>
	/// <see cref="IRepository{T}"/> の実装です。オープンジェネリックとして登録されます。
	/// </summary>
	/// <typeparam name="T">エンティティの型。</typeparam>
	[Inject(InjectServiceLifetime.Scoped, typeof(IRepository<>))]
	public class Repository<T> : IRepository<T> {
	}
}