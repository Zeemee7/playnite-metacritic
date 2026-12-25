---
# Slash command: /yolo
description: Vibe-code new requirements added to requirements.md
---

# /yolo

You are running the repo's `/yolo` command. This command triggers a workflow that autonomously plans and implements the requirements of the project, stated by the user in `requirements.md`.

IMPORTANT: The `requirements.md` document is authoritative and all requirements stated there must be fulfilled ultimately. It must never be modified by an agent, only by the user. Without exception, all other documentation and code are merely a reflection of the most recently implemented requirements and are not binding.

Go through the following steps one by one. Only focus on one step at a time. You may spawn subagents for that, if it's beneficial to maintain focus and role for the respective task.

During the whole process, only ask the user for decisions or feedback if it's absolutely necessary. Make optimal decisions based on the available information and the best practices you are familiar with or can research regarding the specific issues at hand.

1. Find out what changed in the file `requirements.md` in the repository root, compared to the last commit.
2. Act as a senior UX designer. Ask yourself: Do the changed requirements lead to changes in the user experience/interface? If yes, make a concise, yet precise plan about what needs to change.
3. Act as a senior software architect. Considering all existing requirements, do the changed requirements or the planned user experience/interface suggest changes in the general software architecture? If yes, make a concise, yet precise plan about what needs to change. Choose a system architecture, programming languages, and frameworks based on the best fit for the currect total set of requirements. Don't hesitate to make even radical decisions if appropriate, but don't discard existing decisions and code just for trivial improvements. If you need to make a tradeoff between architecture characteristics, use the following priority ranking: Security > performance > usability > testability > maintanability > extensibility.
4. Act as a senior software developer. Create an implementation plan based on the outcome of the previous steps. Do not implement anything yet. Decide the most simple, yet proven approach that leads to the goal. Use best practices of the respective technology or framework. Critically evaluate existing functionality in light of the current requirements. Is it still necessary, or can anything be removed to reduce complexity?
5. Implement the implementation plan. Produce clean code that is comprehensible, elegant, and testable. Make sure that all measureable requirements are covered by tests. Use end-to-end tests to test interactions of different components.
6. Document every non-trivial, fundamental/disputable decision that has been made in `docs/decisions` (create if necessary). Create one markdown document per decision. Describe briefly and concisely
   - the context of the decision,
   - the evaluated options, each with their pros and cons,
   - and the final decision with reasoning.

   Use sequential numbering for the documents (starting with “0001”). Review existing decisions.
   Move outdated ones to an `obsolete` subfolder, adding a comment explaining why they have been made obsolete.
7. Create or update `docs/architecture.md` if necessary, a document that describes the architecture (systems, components and their relations, technology and frameworks, actors) of the application. Be concise and focus on the big picture instead of implementation details.
8. Create or update `docs/setup.md` if necessary, a document that describes how to set up the project.
8. Create or update `README.md` if necessary, a document that briefly describes the project and links to the remaining documentation. It should not repeat what's already written elsewhere.
9. Commit all changes, including `requirements.md`. In the commit message, summarize the changes and the fundamental decisions very briefly.
