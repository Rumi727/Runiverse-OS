using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;
using Microsoft.CodeAnalysis.Simplification;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RuniOS.CodeAnalysis.CodeFixes;

/// <summary>
/// Adds <c>[Preserve]</c> on the line above a lifecycle attribute in an assembly marked with <c>[AlwaysLinkAssembly]</c>.<br/>
/// <c>[AlwaysLinkAssembly]</c>가 붙은 어셈블리의 생명주기 특성 위 줄에 <c>[Preserve]</c>를 추가합니다.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(LifecyclePreserveCodeFixProvider)), Shared]
public sealed class LifecyclePreserveCodeFixProvider : CodeFixProvider
{
    const string preserveAttributeName = "UnityEngine.Scripting.Preserve";

    /// <summary>
    /// Gets the diagnostic IDs that this provider can fix.<br/>
    /// 이 제공자가 수정할 수 있는 진단 ID 컬렉션을 가져옵니다.
    /// </summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("ROS0040");

    /// <summary>
    /// Gets the provider that applies this fix to a whole document, project, or solution.<br/>
    /// 이 수정을 문서, 프로젝트, 솔루션 전체에 적용하는 제공자를 가져옵니다.
    /// </summary>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <summary>
    /// Registers the code fix for the reported diagnostics.<br/>
    /// 보고된 진단에 대한 코드 수정을 등록합니다.
    /// </summary>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        SyntaxNode? root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root?.FindNode(context.Span, getInnermostNodeForTie: true).FirstAncestorOrSelf<AttributeSyntax>() is not { } attribute)
            return;

        context.RegisterCodeFix
        (
            CodeAction.Create
            (
                "Add [Preserve]",
                cancellationToken => AddPreserveAsync(context.Document, root, attribute, cancellationToken),
                nameof(LifecyclePreserveCodeFixProvider)
            ),
            context.Diagnostics
        );
    }

    static async Task<Document> AddPreserveAsync(Document document, SyntaxNode root, AttributeSyntax lifecycleAttribute, CancellationToken cancellationToken)
    {
        // 생명주기 특성을 전체 이름으로 쓴 곳(#if 안처럼 using을 두지 않는 곳)은 그 표기를 따름
        if (lifecycleAttribute.Name is QualifiedNameSyntax or AliasQualifiedNameSyntax)
            return document.WithSyntaxRoot(AddPreserve(root, lifecycleAttribute, SyntaxFactory.ParseName(preserveAttributeName)));

        NameSyntax name = SyntaxFactory.ParseName(preserveAttributeName).WithAdditionalAnnotations(Simplifier.Annotation, Simplifier.AddImportsAnnotation);
        document = document.WithSyntaxRoot(AddPreserve(root, lifecycleAttribute, name));
        document = await ImportAdder.AddImportsAsync(document, Simplifier.AddImportsAnnotation, null, cancellationToken).ConfigureAwait(false);
        return await Simplifier.ReduceAsync(document, Simplifier.Annotation, null, cancellationToken).ConfigureAwait(false);
    }

    static SyntaxNode AddPreserve(SyntaxNode root, AttributeSyntax lifecycleAttribute, NameSyntax name)
    {
        // 생명주기 특성 목록 바로 위 줄에 [Preserve]를 따로 둔다.
        // 목록 앞의 주석·전처리기 지시문은 새 줄 위로 옮기고, 생명주기 특성 줄에는 들여쓰기만 남긴다.
        AttributeListSyntax list = (AttributeListSyntax)lifecycleAttribute.Parent!;
        SyntaxTriviaList leadingTrivia = list.GetLeadingTrivia();
        SyntaxTriviaList indentation = leadingTrivia.Count > 0 && leadingTrivia[leadingTrivia.Count - 1].IsKind(SyntaxKind.WhitespaceTrivia)
            ? SyntaxFactory.TriviaList(leadingTrivia[leadingTrivia.Count - 1])
            : SyntaxFactory.TriviaList();
        SyntaxTrivia endOfLine = root.DescendantTrivia().FirstOrDefault(static trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia));
        if (endOfLine.IsKind(SyntaxKind.None))
            endOfLine = SyntaxFactory.LineFeed;

        AttributeListSyntax preserveList = SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Attribute(name)))
            .WithLeadingTrivia(leadingTrivia)
            .WithTrailingTrivia(endOfLine);

        return root.ReplaceNode(list, new[] { preserveList, list.WithLeadingTrivia(indentation) });
    }
}
