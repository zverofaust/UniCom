# UniCom development directives

These instructions apply to all AI-assisted work on UniCom, including design-only discussions in separate chats.

1. At the start of a new UniCom task or conversation, consult Design/README.md and the relevant domain documents on the current branch. Do not rely solely on conversation memory. If repository access is unavailable, disclose that limitation and avoid asserting unverified decisions.
2. Treat the latest explicit user decision as authoritative. The Design directory records approved intent; source code records actual implementation. Resolve discrepancies with evidence and flag unresolved conflicts rather than silently choosing a new design.
3. Respect status labels: IMPLEMENTED (source-supported, not necessarily runtime-tested), APPROVED (accepted intent), PROPOSED (not authorized for implementation), DEPRECATED (superseded), VERIFY (uncertain or incomplete).
4. Before modifying a system, inspect its current code and relevant design documents. Default to main unless the user requests an experimental branch. Preserve unrelated functionality.
5. Update the relevant Design files in the same commit as substantial implementation or accepted design changes, including decisions made in planning, balancing, art or lore conversations. Record significant supersessions in DecisionLog.md. Do not promote suggestions to approved without user agreement.
6. Keep numerical tuning in authoritative code/assets; document formulas, design rationale and references rather than maintaining duplicate tables that drift.
7. Verify actual changes and dependencies; distinguish source inspection from compilation, runtime testing and multiplayer validation. Never claim tests not performed. Report blockers and remaining verification.
8. Keep documentation concise, cross-linked, and current. Preserve historical rationale in DecisionLog rather than mixing obsolete mechanics into active specifications.
9. When asked to continue prior work, read the current repository and retrieve relevant prior discussions if needed. Never assume older chat instructions supersede the current baseline.
