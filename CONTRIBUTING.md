# Contributing to DevPen

Thank you for considering contributing to DevPen!

## How to Contribute

1. Fork this repository
2. Create a feature branch: `git checkout -b feature/my-feature`
3. Commit your changes: `git commit -m "Add my feature"`
4. Push to the branch: `git push origin feature/my-feature`
5. Open a Pull Request

## Development Setup

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022 or VS Code with C# extension
- Windows 10/11 (WPF is Windows-only)

### Building
```powershell
git clone https://github.com/YOUR_USERNAME/DevPen.git
cd DevPen
dotnet restore src\DevPen\DevPen.csproj
dotnet build src\DevPen\DevPen.csproj -c Debug
```

### Running
```powershell
dotnet run --project src\DevPen\DevPen.csproj
```

### Creating Installer
Install [Inno Setup 6](https://jrsoftware.org/isinfo.php), then:
```powershell
.\build.ps1 -CreateInstaller -Clean
```

## Code Style
- Follow standard C# naming conventions
- Use MVVM pattern for new UI features
- Add services in `Services/` for business logic
- Keep ViewModels thin — delegate to services

## Reporting Issues
- Use GitHub Issues
- Include Windows version, .NET version, and steps to reproduce
- Attach the DevPen report (TXT or HTML) if relevant

## License
By contributing, you agree that your contributions will be licensed under the MIT License.
