using System.Collections.Immutable;
using System.Threading;

using Microsoft.CodeAnalysis;

namespace AutoDiAttributes.Generator;

/// <summary>
/// <c>InjectAttribute</c> が付与された型を検証し、DI 登録と診断に変換します。
/// </summary>
internal static class InjectTargetAnalyzer {
	/// <summary>
	/// 型名の表示に使う完全修飾形式です。
	/// </summary>
	private static readonly SymbolDisplayFormat FullyQualifiedFormat = SymbolDisplayFormat.FullyQualifiedFormat;

	/// <summary>
	/// 属性が付与された型を解析します。
	/// </summary>
	/// <param name="implType">属性が付与された実装型。</param>
	/// <param name="attributes">対象の型に付与された <c>InjectAttribute</c>。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>解析結果。</returns>
	public static TypeAnalysisResult Analyze(INamedTypeSymbol implType, ImmutableArray<AttributeData> attributes, CancellationToken cancellationToken) {
		var registrations = ImmutableArray.CreateBuilder<ServiceRegistration>(attributes.Length);
		var diagnostics = ImmutableArray.CreateBuilder<DiagnosticInfo>();
		var implDisplayName = implType.ToDisplayString();

		// 型そのものに問題がある場合は、属性ごとではなく型として 1 回だけ報告する
		var typeError = ValidateImplementationType(implType, implDisplayName);
		if (typeError is not null) {
			var location = attributes.Length > 0 ? GetLocation(attributes[0], cancellationToken) : null;
			diagnostics.Add(typeError with {
				Location = location ?? LocationInfo.From(implType.Locations.FirstOrDefault())
			});
			return new(EquatableArray<ServiceRegistration>.Empty, new(diagnostics.ToImmutable()));
		}

		var isGenericImpl = implType.TypeParameters.Length > 0;
		var implTypeName = isGenericImpl
			? implType.ConstructUnboundGenericType().ToDisplayString(FullyQualifiedFormat)
			: implType.ToDisplayString(FullyQualifiedFormat);

		foreach (var attribute in attributes) {
			cancellationToken.ThrowIfCancellationRequested();
			var location = GetLocation(attribute, cancellationToken);

			// ライフタイム
			var args = attribute.ConstructorArguments;
			if (args.Length == 0 || args[0].Value is not int rawLifetime) {
				// コンストラクター引数が解決できない（コンパイルエラー中など）場合は、コンパイラーのエラーに任せて無視する
				continue;
			}
			if (rawLifetime is < (int)Lifetime.Transient or > (int)Lifetime.Singleton) {
				diagnostics.Add(Create(DiagnosticDescriptors.InvalidLifetime, location, implDisplayName, rawLifetime.ToString()));
				continue;
			}
			var lifetime = (Lifetime)rawLifetime;

			// サービス型（省略時は実装型自身）
			if (args.Length < 2) {
				registrations.Add(new(implTypeName, implTypeName, lifetime, isGenericImpl));
				continue;
			}
			if (args[1].Value is not INamedTypeSymbol serviceType || serviceType.TypeKind is not (TypeKind.Class or TypeKind.Interface)) {
				var name = (args[1].Value as ITypeSymbol)?.ToDisplayString() ?? "null";
				diagnostics.Add(Create(DiagnosticDescriptors.InvalidServiceType, location, name));
				continue;
			}

			if (isGenericImpl || serviceType.IsUnboundGenericType) {
				if (!IsCompatibleOpenGeneric(implType, serviceType)) {
					diagnostics.Add(Create(DiagnosticDescriptors.GenericMismatch, location, implDisplayName, serviceType.ToDisplayString()));
					continue;
				}
				registrations.Add(new(serviceType.ToDisplayString(FullyQualifiedFormat), implTypeName, lifetime, true));
				continue;
			}

			if (!IsAssignableTo(implType, serviceType)) {
				diagnostics.Add(Create(DiagnosticDescriptors.ServiceTypeNotImplemented, location, implDisplayName, serviceType.ToDisplayString()));
				continue;
			}
			registrations.Add(new(serviceType.ToDisplayString(FullyQualifiedFormat), implTypeName, lifetime, false));
		}

		return new(new(registrations.ToImmutable()), new(diagnostics.ToImmutable()));
	}

	/// <summary>
	/// 実装型として登録できる型か検証します。
	/// </summary>
	/// <param name="implType">実装型。</param>
	/// <param name="implDisplayName">診断メッセージ用の型名。</param>
	/// <returns>問題がある場合は位置未設定の診断、問題がなければ <see langword="null"/>。</returns>
	private static DiagnosticInfo? ValidateImplementationType(INamedTypeSymbol implType, string implDisplayName) {
		if (implType.IsStatic) {
			return Create(DiagnosticDescriptors.NotInstantiable, null, implDisplayName, "static");
		}
		if (implType.IsAbstract) {
			return Create(DiagnosticDescriptors.NotInstantiable, null, implDisplayName, "abstract");
		}
		for (var type = implType; type is not null; type = type.ContainingType) {
			if (type.IsFileLocal || type.DeclaredAccessibility is Accessibility.Private or Accessibility.Protected or Accessibility.ProtectedAndInternal) {
				return Create(DiagnosticDescriptors.Inaccessible, null, implDisplayName);
			}
			// ジェネリック型の内側にネストされた型は、オープンジェネリックとして表現できない
			if (!SymbolEqualityComparer.Default.Equals(type, implType) && type.TypeParameters.Length > 0) {
				return Create(DiagnosticDescriptors.GenericMismatch, null, implDisplayName, type.ToDisplayString());
			}
		}
		return null;
	}

	/// <summary>
	/// 実装型がサービス型へ暗黙の参照変換が可能か（同一・継承・実装）判定します。
	/// </summary>
	/// <param name="implType">実装型。</param>
	/// <param name="serviceType">サービス型。</param>
	/// <returns>変換可能であれば <see langword="true"/>。</returns>
	private static bool IsAssignableTo(INamedTypeSymbol implType, INamedTypeSymbol serviceType) {
		for (INamedTypeSymbol? type = implType; type is not null; type = type.BaseType) {
			if (SymbolEqualityComparer.Default.Equals(type, serviceType)) {
				return true;
			}
		}
		foreach (var @interface in implType.AllInterfaces) {
			if (SymbolEqualityComparer.Default.Equals(@interface, serviceType)) {
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// ジェネリックな実装型とオープンジェネリックなサービス型の組み合わせが、DI コンテナで解決可能か判定します。
	/// </summary>
	/// <remarks>
	/// Microsoft.Extensions.DependencyInjection は、実装型の型パラメーターをそのままの順序でサービス型へ渡せる組み合わせのみ解決できます。
	/// </remarks>
	/// <param name="implType">実装型。</param>
	/// <param name="serviceType">サービス型。</param>
	/// <returns>解決可能であれば <see langword="true"/>。</returns>
	private static bool IsCompatibleOpenGeneric(INamedTypeSymbol implType, INamedTypeSymbol serviceType) {
		if (implType.TypeParameters.Length == 0 || !serviceType.IsUnboundGenericType) {
			return false;
		}
		var definition = serviceType.OriginalDefinition;
		if (definition.TypeParameters.Length != implType.TypeParameters.Length) {
			return false;
		}

		bool Matches(INamedTypeSymbol candidate) {
			if (!SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, definition)) {
				return false;
			}
			for (var i = 0; i < candidate.TypeArguments.Length; i++) {
				if (!SymbolEqualityComparer.Default.Equals(candidate.TypeArguments[i], implType.TypeParameters[i])) {
					return false;
				}
			}
			return true;
		}

		for (INamedTypeSymbol? type = implType; type is not null; type = type.BaseType) {
			if (Matches(type)) {
				return true;
			}
		}
		foreach (var @interface in implType.AllInterfaces) {
			if (Matches(@interface)) {
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// 属性の記述位置を取得します。
	/// </summary>
	/// <param name="attribute">属性。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>位置情報。</returns>
	private static LocationInfo? GetLocation(AttributeData attribute, CancellationToken cancellationToken) {
		return LocationInfo.From(attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation());
	}

	/// <summary>
	/// 診断情報を作成します。
	/// </summary>
	/// <param name="descriptor">診断の定義。</param>
	/// <param name="location">位置。</param>
	/// <param name="args">メッセージの書式引数。</param>
	/// <returns>診断情報。</returns>
	private static DiagnosticInfo Create(DiagnosticDescriptor descriptor, LocationInfo? location, params string[] args) {
		return new(descriptor, location, new(ImmutableArray.Create(args)));
	}
}