---
name: csharp-xaml-graph-profile
description: 'The shape a C#/XAML conventions profile reply must take: one JSON object, keys limited to the accepted format'
---
<!-- csharp-xaml-graph: generated reference file; edits are replaced on the next update. -->

# The reply shape

Reply with one JSON object only, in this shape. Leave out every key you are not sure about: an
absent key keeps the built-in convention.

```json
{
  "version": 1,
  "repository": "<the folder name>",
  "layers": {
    "rules": [
      {
        "layer": "service",
        "nameSuffixes": [
          "Handler"
        ],
        "namespaceSegments": [
          "Services"
        ]
      },
      {
        "layer": "viewmodel",
        "nameSuffixes": [
          "Screen"
        ]
      }
    ],
    "default": "model"
  },
  "links": {
    "genericPairCalls": [
      "Configure"
    ],
    "typeofPairCalls": [
      "RegisterRoute"
    ],
    "dependencyPropertyCall": [
      "Register",
      "RegisterAttached"
    ],
    "addCallPattern": "^Add[A-Z]",
    "serviceLocator": [
      "GetService"
    ],
    "dataContextCasts": [
      "is",
      "as"
    ]
  },
  "findings": {
    "entryPoints": [
      "App",
      "Program"
    ],
    "transparentBases": [
      "Page",
      "UserControl"
    ],
    "generatedMembers": [
      {
        "attribute": "RelayCommand",
        "on": "method",
        "form": "commandSuffix"
      }
    ]
  },
  "files": {
    "include": [
      "**/*.cs",
      "**/*.xaml"
    ],
    "exclude": [
      "**/obj/**"
    ]
  }
}
```
