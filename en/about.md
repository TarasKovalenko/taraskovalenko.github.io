---
layout: page
lang: en
locale: en_US
title: About
description: Taras Kovalenko, lead software engineer working with .NET, distributed systems, cloud platforms, and AI.
permalink: /en/about/
translation_url: /about/
translation_lang: uk
---

This is where I share what I learn working with .NET and web development: tutorials, explanations of what is changing in software development right now, and detailed write-ups of problems I run into at work, along with how I solved them.

I write for developers who can use this in their own projects. If you spot a mistake or a missing detail, or have an idea for an article, leave a comment or write to me directly.

## About me

I'm a lead software engineer with more than 10 years of experience designing and building web applications and distributed systems. I work with modern **.NET**, **ASP.NET Core**, **Entity Framework**, and **TypeScript**, building fast APIs, services, and developer tools. I design *cloud-native* solutions for **Azure** and **AWS**, and use **Docker**, **Kubernetes**, automated CI/CD, and observability based on **OpenTelemetry**. In distributed systems I apply *event-driven architecture*, **RabbitMQ**, **Azure Service Bus**, *CQRS*, and *Domain-Driven Design*. A separate part of my work is bringing **AI** into applications, including AI-native services and tools built on the **Model Context Protocol**. I focus on solutions that stay scalable, reliable, and understandable over years of maintenance.

## Open-source projects

I actively build tools that improve code quality and developer productivity.

[AzVault](https://github.com/TarasKovalenko/AzVault) is a cross-platform desktop client for working safely with Azure Key Vault. It is built with Tauri 2, Rust, React, and TypeScript, authenticates through the Azure CLI, and does not store secret values or refresh tokens locally.

Key features:

- Viewing and managing secrets, keys, and certificates
- Creating, deleting, recovering, and purging secrets
- Importing secrets from JSON and safe bulk operations
- Global search and a command palette
- A local audit log with sensitive data redacted
- Windows, macOS, and Linux support

[EntityLengths.Analyzer](https://github.com/TarasKovalenko/EntityLengths.Analyzer) is a Roslyn analyzer that helps enforce string length limits in C# code. It analyzes property assignments and checks them against the limits defined in attributes or Entity Framework configurations.

What it does:

- Checks string length limits automatically
- Integrates with Entity Framework configurations
- Supports attributes for defining limits
- Warns at compile time

[EntityLengths.Generator](https://github.com/TarasKovalenko/EntityLengths.Generator) is a C# source generator that creates string length constants from Entity Framework configurations and data annotations. By analyzing your model configurations, it removes the need to maintain constants by hand and lowers the risk of hard-coded length values in your application.

What you get:

- Constants generated from EF configurations
- Data Annotations support
- Fewer mistakes when refactoring
- Code that is easier to maintain

[CentralConfigGenerator](https://github.com/TarasKovalenko/CentralConfigGenerator) is a `dotnet tool` that creates centralized configuration files for .NET projects. `CentralConfigGenerator` analyzes your solution structure and creates correctly configured `Directory.Build.props` and `Directory.Packages.props` files, so settings stay consistent across all your projects.
