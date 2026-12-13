---
name: code-analysis
description: Mandatory project rules for the standalone RuniOS.CodeAnalysis Roslyn projects - C# conventions that differ from the Unity code, source generator output, and diagnostics. Use before investigating, writing, or reviewing anything under RuniOS.CodeAnalysis, RuniOS.CodeAnalysis.CodeFixes, or RuniOS.CodeAnalysis.Tests.
---

# Standalone RuniOS.CodeAnalysis

- `RuniOS.CodeAnalysis` is a standalone Roslyn/.NET project, independent of the Unity runtime and editor projects.
- Do not apply Unity-specific C# conventions to files under `RuniOS.CodeAnalysis`: do not add a file-level `#nullable enable` directive or block-scoped namespace declarations. Preserve the existing file-scoped namespace style.
- The general C# rule requiring `#nullable enable` does not apply to `RuniOS.CodeAnalysis`. Its project-level nullable configuration remains authoritative.
- For `RuniOS.CodeAnalysis`, inspect its own project and source configuration instead of requiring Unity assembly files such as `GenericGlobalUsing`, `GenericEditorGlobalUsing`, or `AssemblyInfo`.

## Generators and Diagnostics

- A source generator must not emit code that fails to compile. When the input does not meet its requirements, skip that output instead of emitting broken code.
- Generated code must compile with Unity's default C# version (C# 9) whenever the feature allows it. When a newer version enables better output, such as `params ReadOnlySpan` in C# 13, emit the better form there, fall back on older versions, and report the fallback as a warning.
- Whenever a generator skips or degrades its output, an analyzer must tell the user why: which symbol or argument caused it, and what to change. Never skip silently.
- A compiler error for the same code is not by itself a reason to omit or remove a diagnostic. Omit it only when the compiler message already explains the actual cause, or when the invalid state can no longer occur.
- Report rules from analyzers, not from generators. A generator reports only what it alone can detect.
