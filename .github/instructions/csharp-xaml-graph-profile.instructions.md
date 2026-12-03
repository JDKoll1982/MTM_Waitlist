---
description: 'Every key a C#/XAML conventions profile (csharp-xaml-graph.profile.json) accepts, with its shape, requiredness and fallback.'
applyTo: '**/csharp-xaml-graph.profile.json'
---
<!-- csharp-xaml-graph: generated reference file; edits are replaced on the next update. -->

# The conventions profile format

Every key the profile accepts is described below: what it means, the shape of its value,
whether it is required, and what the extension does when it is absent. Do not write a key this
file does not name, and do not rename or re-nest one of these.

The profile format is closed: these are all the keys it accepts.
An absent key keeps the built-in convention described under it.
A key that is not listed here is not part of the format, and is reported rather than used.

At the top of the file:
- version (the number 1, required)
  States which version of the profile format this file uses.
  If absent: A profile without it cannot be used, and the built-in conventions apply.
- repository (text, optional)
  Names the repository this profile describes. It is read by people and never used to match a folder.
  If absent: The profile describes whichever folder holds it.
- layers (a section holding the rules that place a type in a layer, optional)
  Places types in the four layers the graph colours by.
  If absent: The built-in layer rules and the built-in default layer apply.
- links (a section holding the calls that draw a dependency, optional)
  Recognises how this repository registers, resolves and binds types.
  If absent: The built-in link detection applies.
- findings (a section holding the rules that change what the cleanup report counts, optional)
  Adjusts the cleanup findings to what this repository actually does.
  If absent: The built-in findings rules apply.
- files (a section deciding which files are read, optional)
  Decides which files the analysis reads.
  If absent: The built-in file selection applies.

In layers, which places types in a layer:
- layers.rules (a list of layer rules, optional)
  Each rule places a type in a layer when every condition it states holds. The first rule that matches decides, so the order is the precedence.
  If absent: The built-in layer rules apply.
- layers.default (one of view, viewmodel, service, model, optional)
  The layer for a type no rule matches.
  One of: view, viewmodel, service, model.
  If absent: A type no rule matches is placed in the model layer.

Inside each entry of layers.rules:
- layers.rules[].layer (one of view, viewmodel, service, model, optional)
  The layer this rule assigns when it matches.
  One of: view, viewmodel, service, model.
  If absent: A rule with no layer states nothing, so it is skipped.
- layers.rules[].kinds (a list of text, each one of class, interface, enum, record, struct, optional)
  Restricts the rule to these declaration kinds.
  One of: class, interface, enum, record, struct.
  If absent: The rule applies to a declaration of any kind.
- layers.rules[].nameSuffixes (a list of text, optional)
  Matches when the type name ends with one of these.
  If absent: The rule does not test the end of the name.
- layers.rules[].namePrefixes (a list of text, optional)
  Matches when the type name starts with one of these.
  If absent: The rule does not test the start of the name.
- layers.rules[].namespaceSegments (a list of text, optional)
  Matches when the namespace has a segment exactly equal to one of these. A substring test would make Models match ViewModels, so only whole segments count.
  If absent: The rule does not test the namespace.
- layers.rules[].unlessNameSuffixes (a list of text, optional)
  Stops the rule applying when the type name ends with one of these, which is how a row model beside the view models stays a model.
  If absent: Nothing stops the rule once its other conditions hold.

In links, which recognises how a type is registered, resolved or bound:
- links.genericPairCalls (a list of text, optional)
  Method names called as x.Call<TA, TB>(): draws a resolves edge from the second type to the first and registers both.
  If absent: The built-in name Configure applies.
- links.typeofPairCalls (a list of text, optional)
  Method names called as x.Call(typeof(TA), typeof(TB)): draws a resolves edge and registers the first type.
  If absent: The built-in name RegisterRoute applies.
- links.dependencyPropertyCall (text, or a list of text, optional)
  Method names called as x.Call(nameof(P), typeof(TValue), typeof(TOwner)): draws a getservice edge when the value type is a view model. Give a list where the repository registers in more than one way, for example Register and RegisterAttached.
  If absent: The built-in name Register applies.
- links.addCallPattern (a regular expression, optional)
  A registration method name matches this pattern. One type argument registers that type; two pair an implementation with the interface it serves.
  If absent: The built-in pattern ^Add[A-Z] applies.
- links.serviceLocator (a list of text, optional)
  Method names that read a service from the container rather than being a plain call.
  If absent: The built-in names GetService and GetRequiredService apply.
- links.dataContextCasts (a list of text, optional)
  Cast keywords that, applied to the data context with an interface type, draw a binding edge.
  If absent: The built-in keywords is and as apply.

In findings, which changes what the cleanup report counts:
- findings.entryPoints (a list of text, optional)
  Type names that are never reported unused.
  If absent: The built-in entry-point names apply.
- findings.transparentBases (a list of text, optional)
  Base type names that add no bindable members, so a binding to a member they do not declare is genuinely missing.
  If absent: The built-in transparent base names apply.
- findings.exemptions (a list of exceptions, optional)
  Findings this repository documents as deliberate. Each suppressed finding is still listed, marked with the reason.
  If absent: Nothing is suppressed.
- findings.generatedMembers (a list of generated-member rules, optional)
  Members the compiler generates from an attribute, so a binding to one is not a dead binding.
  If absent: The built-in generated-member rules apply.

Inside each entry of findings.generatedMembers:
- findings.generatedMembers[].attribute (text, optional)
  The attribute name without brackets, for example RelayCommand.
  If absent: A rule with no attribute states nothing, so it is skipped.
- findings.generatedMembers[].on (one of method, field, optional)
  Which declaration carries the attribute.
  One of: method, field.
  If absent: A rule without it states nothing, so it is skipped.
- findings.generatedMembers[].form (one of commandSuffix, pascalCaseWithoutPrefix, optional)
  How the generated member is named. commandSuffix yields NameCommand, and StemCommand for a name ending in Async. pascalCaseWithoutPrefix strips leading underscores and upper-cases the first letter.
  One of: commandSuffix, pascalCaseWithoutPrefix.
  If absent: A rule without it states nothing, so it is skipped.

Inside each entry of findings.exemptions:
- findings.exemptions[].rule (text, optional)
  The finding kind or convention rule id the exception answers.
  If absent: An exception with no rule is skipped and named.
- findings.exemptions[].file (text, optional)
  The workspace-relative file the exception applies to.
  If absent: An exception with no file is skipped and named.
- findings.exemptions[].line (a whole number, optional)
  The line to suppress. Absent suppresses every finding of that rule in that file.
  If absent: Every finding of that rule in that file is suppressed.
- findings.exemptions[].reason (text, optional)
  Why the deviation is deliberate, so the report carries an audit trail.
  If absent: An exception with no reason is skipped and named.

In files, which decides which files are read:
- files.include (a list of text, optional)
  Glob patterns, relative to the workspace folder, describing the files to read.
  If absent: The built-in include patterns apply.
- files.exclude (a list of text, optional)
  Glob patterns excluded from the read.
  If absent: The built-in exclude patterns apply.
