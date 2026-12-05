<!-- IMPORTANT: All links in this file must be absolute URLs.
     This file is distributed in packages and relative links will not resolve. -->

# ![CanvasPilot: AI-assisted drawing creation with CanvasNet][hero]

[![GitHub forks][badge-forks]][link-forks]
[![GitHub stars][badge-stars]][link-stars]
[![GitHub contributors][badge-contributors]][link-contributors]
[![License][badge-license]][link-license]
[![Build][badge-build]][link-build]
[![Quality Gate][badge-quality]][link-quality]
[![Security][badge-security]][link-security]

## What is CanvasPilot?

CanvasPilot is a Windows desktop app for creating pictures with an AI copilot. You describe a picture by typing or
speaking, and the copilot builds it with the [CanvasNet][link-canvasnet] library, compositing SVG, Mermaid, PlantUML,
Vega-Lite, OpenSCAD, PDF, PowerPoint, and Visio pages, and raster images (even images nested in images) into a
standalone picture for email, presentations, and other media. There is no Markdown or PDF document pipeline to set up.

The workflow runs from a project folder to a picture you can export, copy, or drag into another program. When the
picture is not right, you mark the problems on it or ask for changes, and go around again.

![The main window of CanvasPilot in the dark theme, open on the project Continuous Compliance: the explorer lists
compliance-pipeline.svg; on the stage is the picture the copilot made from one request, a one-slide overview of a
continuous-compliance pipeline with five stage cards (code commit, build and test, requirements trace, review evidence,
release documents) and a legend of four tools; and the conversation at the right shows the request, the tool rows of
the copilot, its short answer, and a line with the tokens, the premium multiplier, and the time of the
turn][main-window-example]

![Workflow of CanvasPilot in five steps: open a project, describe the picture by typing or speaking and drop in files,
the AI copilot drafts it with CanvasNet, a live preview shows the result, and you export or share the PNG; a
return arrow from the preview to the description step is for marking problems or asking for changes][workflow]

## Features

- 💬 **AI Copilot Chat**: Describe a picture; the copilot writes, renders, checks, and fixes it
- 🎙️ **Type or Speak**: Write your request or dictate it with push-to-talk (hold F9)
- 📎 **Attachments**: Add files, folders, and images by drag and drop, paste, or the paperclip
- 🖍️ **Mark Problems**: Draw numbered boxes, ellipses, arrows, and strokes with notes on the picture
- 🧩 **Many Formats**: SVG, Mermaid, PlantUML, Vega-Lite, OpenSCAD, PDF, PowerPoint, Visio, and images
- 👁️ **Live Preview**: CanvasNet redraws the picture as its files change, with zoom and error hints
- 📤 **Export and Share**: Save a PNG, copy the image, or drag the picture into another program
- 📁 **Projects**: One folder per project, a thumbnail explorer, and a welcome screen of recent ones
- 🎨 **Style Kits**: Reusable palettes, fonts, and sizes, with preset export sizes and style checks
- 🤖 **Your Choice of AI**: A local Ollama server or your installed GitHub Copilot CLI
- 📚 **Drawing Knowledge**: Built-in CanvasNet help cards and a project guide, with no network needed
- 🔒 **Confined Copilot**: The copilot uses only CanvasPilot's own tools, inside the project folder
- 🌗 **Modern Interface**: Dark and light themes, full keyboard access, and screen-reader names
- 🪟 **Windows Installer**: One self-contained MSI for 64-bit Windows; no .NET install needed
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]

## Installation

Download `CanvasPilot-{version}-win-x64.msi` from the [releases page][link-releases], run it, and start CanvasPilot
from the Start Menu. Nothing else is required to render pictures.

## Getting Started

1. Choose an AI provider in **Tools > Settings... > AI Provider**, then choose **Check connection**:
   - **Ollama**: Install [Ollama][link-ollama] and pull a model that can call tools (a vision-capable one lets the
     copilot see your marks and pictures). No GitHub account is needed.
   - **GitHub Copilot**: Install the GitHub Copilot CLI and sign in: run `copilot`, then type `/login`.
2. Optionally set up dictation in **Tools > Settings... > Speech**: pick your microphone and download the speech models.
3. Choose **New project** on the welcome screen, then describe a picture in the conversation pane.
4. Mark what is wrong on the picture or ask for changes, and go around again.
5. Right-click the picture to copy it or export it as a PNG, or drag it into another program.

The copilot overwrites the files it changes with no backup, so keep your projects under source control.

![The welcome screen of CanvasPilot in the dark theme: the New project and Open project buttons and the three steps
Describe, Mark, and Share at the left, and at the right four recent projects, each with a small picture of its first
drawing, its folder, when it was opened, and how many pictures it holds][welcome]

## Learn More

- [User Guide][link-guide]: Installation, the window, projects, the conversation, marking pictures, the AI providers
  (sign-in, models, context size), style kits, settings, and troubleshooting
- [Planned Features][link-planned]: What is coming next, such as spoken replies and Linux and macOS builds
- [CanvasNet][link-canvasnet]: The library that draws the pictures
- [Ollama][link-ollama]: The local model server that the copilot can work with
- [Speech][link-speech]: The library behind dictation
- [Releases][link-releases]: Installer packages and release notes
- [Contributing][link-contributing]: Reporting bugs, suggesting features, and submitting pull requests
Copyright (c) DEMA Consulting. Licensed under the MIT License. See [LICENSE][link-license] for details.

<!-- Image References -->
[hero]: https://raw.githubusercontent.com/demaconsulting/CanvasPilot/main/docs/images/hero.png
[workflow]: https://raw.githubusercontent.com/demaconsulting/CanvasPilot/main/docs/images/workflow.png
[main-window-example]: https://raw.githubusercontent.com/demaconsulting/CanvasPilot/main/docs/images/main-window-example.png
[welcome]: https://raw.githubusercontent.com/demaconsulting/CanvasPilot/main/docs/images/welcome.png

<!-- Badge References -->
[badge-forks]: https://img.shields.io/github/forks/demaconsulting/CanvasPilot?style=plastic
[badge-stars]: https://img.shields.io/github/stars/demaconsulting/CanvasPilot?style=plastic
[badge-contributors]: https://img.shields.io/github/contributors/demaconsulting/CanvasPilot?style=plastic
[badge-license]: https://img.shields.io/github/license/demaconsulting/CanvasPilot?style=plastic
[badge-build]: https://img.shields.io/github/actions/workflow/status/demaconsulting/CanvasPilot/build_on_push.yaml?style=plastic
[badge-quality]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_CanvasPilot&metric=alert_status
[badge-security]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_CanvasPilot&metric=security_rating

<!-- Link References -->
[link-forks]: https://github.com/demaconsulting/CanvasPilot/network/members
[link-stars]: https://github.com/demaconsulting/CanvasPilot/stargazers
[link-contributors]: https://github.com/demaconsulting/CanvasPilot/graphs/contributors
[link-license]: https://github.com/demaconsulting/CanvasPilot/blob/main/LICENSE
[link-build]: https://github.com/demaconsulting/CanvasPilot/actions/workflows/build_on_push.yaml
[link-quality]: https://sonarcloud.io/dashboard?id=demaconsulting_CanvasPilot
[link-security]: https://sonarcloud.io/dashboard?id=demaconsulting_CanvasPilot
[link-releases]: https://github.com/demaconsulting/CanvasPilot/releases
[link-contributing]: https://github.com/demaconsulting/CanvasPilot/blob/main/CONTRIBUTING.md
[link-guide]: https://github.com/demaconsulting/CanvasPilot/tree/main/docs/user_guide
[link-planned]: https://github.com/demaconsulting/CanvasPilot/blob/main/docs/user_guide/introduction.md#planned-features
[link-canvasnet]: https://github.com/demaconsulting/CanvasNet
[link-ollama]: https://ollama.com
[link-speech]: https://github.com/demaconsulting/Speech
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
