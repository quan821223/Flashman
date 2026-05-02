  你要編譯/執行，直接在專案根目錄 D:\yqgithub\Flashman\src 跑：

  dotnet restore src.sln
  dotnet build src.sln
  dotnet run --project .\Flashman.Avalonia\Flashman.Avalonia.csproj

  如果要出發佈版：

  dotnet publish .\Flashman.Avalonia\Flashman.Avalonia.csproj -c Release -r win-x64 --self-contained false