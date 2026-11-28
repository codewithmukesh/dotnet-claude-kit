using System.ComponentModel;
using System.Text.Json;
using CWM.RoslynNavigator.Responses;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;
using ModelContextProtocol.Server;

namespace CWM.RoslynNavigator.Tools;

[McpServerToolType]
public static class GetSymbolDetailTool
{
    [McpServerTool(Name = "get_symbol_detail"), Description("One symbol: kind, signature, parameters, declared type and nullability, accessibility, XML doc summary, definition, SymbolId; no body. Pass symbolName (name or SymbolId), or file + line with the identifier text or a column to resolve what that identifier binds to (also reports its expression type there).")]
    public static async Task<string> ExecuteAsync(
        WorkspaceManager workspace,
        [Description("Name or SymbolId; omit with file + line")] string? symbolName = null,
        string? containingType = null,
        [Description("Path suffix (position mode)")] string? file = null,
        [Description("1-based line")] int? line = null,
        [Description("Identifier on that line (preferred over column)")] string? text = null,
        [Description("1-based; used when text is absent")] int? column = null,
        [Description("Which occurrence of text on the line, 1-based")] int occurrence = 1,
        CancellationToken ct = default)
    {
        var notReady = await workspace.EnsureReadyOrStatusAsync(ct);
        if (notReady is not null) return notReady;

        var positional = file is not null || line is not null;
        if (positional && !string.IsNullOrWhiteSpace(symbolName))
            return Error(ErrorCodes.InvalidArgument, "Pass either symbolName or file + line, not both.");
        if (positional && (file is null || line is null))
            return Error(ErrorCodes.InvalidArgument, "Position mode needs both file and line.");
        if (!positional && string.IsNullOrWhiteSpace(symbolName))
            return Error(ErrorCodes.InvalidArgument, "Pass symbolName (a name or SymbolId), or file + line.");

        if (!positional)
        {
            var lookupName = SymbolResolver.Qualify(symbolName!, containingType);
            var resolved = await SymbolResolver.ResolveOrErrorAsync(workspace, lookupName, ct: ct);
            if (resolved.Failed) return resolved.Error;

            return ToolJson.Serialize(Describe(workspace, resolved.Symbol, null, null, ct));
        }

        return await ExecuteAtPositionAsync(workspace, file!, line!.Value, text, column, Math.Max(1, occurrence), ct);
    }

    private static async Task<string> ExecuteAtPositionAsync(
        WorkspaceManager workspace, string file, int line, string? text, int? column, int occurrence, CancellationToken ct)
    {
        var solution = workspace.GetSolution();
        if (solution is null)
            return Error(ErrorCodes.InvalidArgument, "No solution is loaded.");

        var documents = DocumentResolver.FindDocuments(solution, file);
        if (documents.Count == 0)
            return Error(ErrorCodes.FileNotFound, $"File '{file}' is not part of any project in the solution.");

        // One file compiled by several target frameworks is still one file.
        var paths = documents.Select(d => d.FilePath!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (paths.Count > 1)
        {
            return ToolJson.Serialize(new ErrorResponse(ErrorCodes.AmbiguousMatch,
                $"'{file}' matches {paths.Count} files. Pass a longer path.",
                [.. paths.Take(10).Select(p => new SymbolCandidate(workspace.ToRelativePath(p), "file", workspace.ToRelativePath(p), 0))]));
        }

        var document = documents[0];
        var sourceText = await document.GetTextAsync(ct);
        if (line < 1 || line > sourceText.Lines.Count)
            return Error(ErrorCodes.InvalidArgument, $"Line {line} is outside '{file}' (1-{sourceText.Lines.Count}).");

        var root = await document.GetSyntaxRootAsync(ct);
        var semanticModel = await document.GetSemanticModelAsync(ct);
        if (root is null || semanticModel is null)
            return Error(ErrorCodes.NoSource, $"'{file}' has no syntax tree.");

        var textLine = sourceText.Lines[line - 1];
        var token = FindToken(root, semanticModel, textLine, text, column, occurrence, ct);
        if (token is not { } found)
        {
            return Error(ErrorCodes.SymbolNotFound, text is not null
                ? $"'{text}' does not occur {(occurrence > 1 ? $"{occurrence} times " : "")}on line {line} of '{file}'. Line reads: {textLine.ToString().Trim()}"
                : $"No identifier on line {line} of '{file}' binds to a symbol. Line reads: {textLine.ToString().Trim()}");
        }

        var symbol = await ResolveSymbolAsync(document, semanticModel, found, ct);
        if (symbol is null)
        {
            return Error(ErrorCodes.SymbolNotFound,
                $"'{found.Text}' at {line}:{found.GetLocation().GetLineSpan().StartLinePosition.Character + 1} does not bind to a symbol (keyword, literal, or unresolved name).");
        }

        return ToolJson.Serialize(Describe(workspace, symbol, semanticModel, found, ct));
    }

    /// <summary>
    /// Picks the token to resolve. Text: the n-th token on the line whose text equals it, else
    /// the token at the n-th raw occurrence. Column: the token at that position. Neither: the
    /// first identifier on the line that binds to something.
    /// </summary>
    private static SyntaxToken? FindToken(
        SyntaxNode root, SemanticModel model, TextLine textLine, string? text, int? column, int occurrence, CancellationToken ct)
    {
        var lineTokens = root.DescendantTokens(textLine.Span)
            .Where(t => textLine.Span.Contains(t.Span.Start))
            .ToList();

        if (!string.IsNullOrWhiteSpace(text))
        {
            var needle = text.Trim();
            var exact = lineTokens.Where(t => t.ValueText == needle || t.Text == needle).ToList();
            if (exact.Count >= occurrence) return exact[occurrence - 1];

            var lineString = textLine.ToString();
            var index = -1;
            for (var n = 0; n < occurrence; n++)
            {
                index = lineString.IndexOf(needle, index + 1, StringComparison.Ordinal);
                if (index < 0) return null;
            }
            return root.FindToken(textLine.Start + index);
        }

        if (column is { } col)
        {
            var position = textLine.Start + Math.Clamp(col - 1, 0, Math.Max(0, textLine.Span.Length - 1));
            return root.FindToken(position);
        }

        foreach (var candidate in lineTokens)
        {
            if (!candidate.IsKind(SyntaxKind.IdentifierToken) || candidate.Parent is null) continue;

            if (model.GetDeclaredSymbol(candidate.Parent, ct) is not null
                || model.GetSymbolInfo(candidate.Parent, ct).Symbol is not null)
            {
                return candidate;
            }
        }

        return null;
    }

    private static async Task<ISymbol?> ResolveSymbolAsync(
        Document document, SemanticModel model, SyntaxToken token, CancellationToken ct)
    {
        var symbol = await SymbolFinder.FindSymbolAtPositionAsync(document, token.SpanStart, ct);
        if (symbol is not null) return symbol;

        if (token.Parent is not { } parent) return null;

        if (model.GetDeclaredSymbol(parent, ct) is { } declared) return declared;

        // Overload resolution failed: the candidates are still what the name refers to.
        var info = model.GetSymbolInfo(parent, ct);
        return info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
    }

    /// <summary>
    /// Builds the response. <paramref name="model"/> and <paramref name="token"/> are set only in
    /// position mode, where they add the token echo, declaration flag, and expression types.
    /// </summary>
    private static SymbolDetail Describe(
        WorkspaceManager workspace, ISymbol symbol, SemanticModel? model, SyntaxToken? token, CancellationToken ct)
    {
        var (declaredType, declaredNullability) = symbol switch
        {
            ILocalSymbol local => (local.Type, local.NullableAnnotation),
            IParameterSymbol parameter => (parameter.Type, parameter.NullableAnnotation),
            IFieldSymbol field => (field.Type, field.NullableAnnotation),
            IPropertySymbol property => (property.Type, property.NullableAnnotation),
            IEventSymbol @event => (@event.Type, @event.NullableAnnotation),
            IMethodSymbol method => (method.ReturnType, method.ReturnNullableAnnotation),
            _ => ((ITypeSymbol?)null, NullableAnnotation.None)
        };

        string? tokenText = null, expressionType = null, expressionNullability = null, convertedType = null;
        int? tokenLine = null, tokenColumn = null;
        var isDeclaration = false;

        if (model is not null && token is { } found)
        {
            var tokenPosition = found.GetLocation().GetLineSpan().StartLinePosition;
            tokenText = found.Text;
            tokenLine = tokenPosition.Line + 1;
            tokenColumn = tokenPosition.Character + 1;
            isDeclaration = found.Parent is { } parent
                && SymbolEqualityComparer.Default.Equals(model.GetDeclaredSymbol(parent, ct), symbol);

            if (!isDeclaration && ExpressionAt(found) is { } expression)
            {
                var typeInfo = model.GetTypeInfo(expression, ct);
                if (typeInfo.Type is { } type)
                {
                    expressionType = type.ToDisplayString();
                    expressionNullability = FlowState(typeInfo.Nullability.FlowState);
                    if (typeInfo.ConvertedType is { } converted
                        && !SymbolEqualityComparer.IncludeNullability.Equals(converted, type))
                    {
                        convertedType = converted.ToDisplayString();
                    }
                }
            }
        }

        var definition = symbol.OriginalDefinition;
        var location = SymbolResolver.GetLocation(definition);
        var inSource = location is not null;

        List<ParameterDetail>? parameters = symbol is IMethodSymbol { Parameters.Length: > 0 } methodSymbol
            ? [.. methodSymbol.Parameters.Select(p => new ParameterDetail(
                Name: p.Name,
                Type: p.Type.ToDisplayString(),
                DefaultValue: p.HasExplicitDefaultValue ? p.ExplicitDefaultValue?.ToString() : null))]
            : null;

        return new SymbolDetail(
            Name: symbol.Name,
            Kind: SymbolResolver.GetKindString(symbol),
            Signature: symbol.ToDisplayString(),
            Accessibility: symbol.DeclaredAccessibility.ToString().ToLowerInvariant(),
            ContainingType: symbol.ContainingType?.ToDisplayString(),
            Namespace: symbol.ContainingNamespace is { IsGlobalNamespace: false } ns ? ns.ToDisplayString() : null,
            SymbolId: SymbolResolver.GetSymbolId(symbol),
            DeclaredType: declaredType?.ToDisplayString(),
            DeclaredNullability: declaredType is null ? null : Annotation(declaredNullability),
            Parameters: parameters,
            XmlDoc: ExtractXmlSummary(definition.GetDocumentationCommentXml()),
            File: location is { } loc ? workspace.ToRelativePath(loc.File) : "metadata",
            Line: location?.Line ?? 0,
            IsGenerated: inSource && new GeneratedCodeIndex(workspace).IsGenerated(definition, ct),
            Assembly: inSource ? null : definition.ContainingAssembly?.Name,
            Token: tokenText,
            TokenLine: tokenLine,
            TokenColumn: tokenColumn,
            IsDeclaration: isDeclaration,
            ExpressionType: expressionType,
            ExpressionNullability: expressionNullability,
            ConvertedType: convertedType);
    }

    private static string? ExtractXmlSummary(string? xmlDoc)
    {
        if (string.IsNullOrEmpty(xmlDoc))
            return null;

        var summaryStart = xmlDoc.IndexOf("<summary>", StringComparison.Ordinal);
        var summaryEnd = xmlDoc.IndexOf("</summary>", StringComparison.Ordinal);

        if (summaryStart < 0 || summaryEnd <= summaryStart)
            return null;

        return xmlDoc[(summaryStart + 9)..summaryEnd]
            .Replace("\r\n", " ")
            .Replace("\n", " ")
            .Trim();
    }

    /// <summary>
    /// The expression whose type answers "what is this identifier here": the identifier
    /// itself, or the member access / conditional access it names the right side of.
    /// </summary>
    private static ExpressionSyntax? ExpressionAt(SyntaxToken token)
    {
        if (token.Parent is not ExpressionSyntax expression) return null;

        return expression.Parent switch
        {
            MemberAccessExpressionSyntax access when access.Name == expression => access,
            MemberBindingExpressionSyntax binding => binding,
            _ => expression
        };
    }

    private static string Annotation(NullableAnnotation annotation) => annotation switch
    {
        NullableAnnotation.Annotated => "nullable",
        NullableAnnotation.NotAnnotated => "non-nullable",
        _ => "oblivious"
    };

    private static string? FlowState(NullableFlowState state) => state switch
    {
        NullableFlowState.MaybeNull => "maybe-null",
        NullableFlowState.NotNull => "not-null",
        _ => null
    };

    private static string Error(string code, string message) =>
        ToolJson.Serialize(new ErrorResponse(code, message));
}
