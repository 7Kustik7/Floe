# Floe — окно установки в стиле загрузчика (вместо чёрной консоли).
# Сама сборка идёт в скрытом процессе build.ps1, а это окно показывает шаги и прогресс.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$root = $PSScriptRoot
$statusFile = Join-Path $root 'build_status.txt'
Remove-Item $statusFile -ErrorAction SilentlyContinue

[xml]$xaml = @'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Floe — установка" Width="420" Height="360" WindowStartupLocation="CenterScreen"
        WindowStyle="None" AllowsTransparency="True" Background="Transparent" ResizeMode="NoResize" ShowInTaskbar="True">
  <Border CornerRadius="14" Background="#FF17171B" BorderBrush="#FF2B2B31" BorderThickness="1" Margin="10">
    <Border.Effect><DropShadowEffect BlurRadius="18" ShadowDepth="3" Opacity="0.55" Color="Black"/></Border.Effect>
    <Grid>
      <Button x:Name="CloseBtn" Content="✕" Width="30" Height="30" HorizontalAlignment="Right" VerticalAlignment="Top" Margin="0,8,8,0"
              Background="Transparent" Foreground="#FF8D8D96" BorderThickness="0" FontSize="13" Cursor="Hand" Visibility="Collapsed"/>
      <StackPanel VerticalAlignment="Center" HorizontalAlignment="Center" Width="320">
        <Image x:Name="Logo" Width="88" Height="88" RenderTransformOrigin="0.5,0.5">
          <Image.RenderTransform><ScaleTransform x:Name="LogoScale" ScaleX="1" ScaleY="1"/></Image.RenderTransform>
        </Image>
        <TextBlock Text="Floe" Foreground="White" FontSize="22" FontWeight="SemiBold" HorizontalAlignment="Center" Margin="0,14,0,0" FontFamily="Segoe UI Variable Display, Segoe UI"/>
        <TextBlock x:Name="Status" Text="Подготовка…" Foreground="#FFB4B4BE" FontSize="12.5" HorizontalAlignment="Center" Margin="0,8,0,0"
                   TextAlignment="Center" TextWrapping="Wrap" FontFamily="Segoe UI Variable Text, Segoe UI"/>
        <Border Height="4" CornerRadius="2" Background="#FF2B2B31" Margin="30,16,30,0">
          <Border x:Name="Bar" Height="4" CornerRadius="2" HorizontalAlignment="Left" Width="0">
            <Border.Background>
              <LinearGradientBrush StartPoint="0,0" EndPoint="1,0">
                <GradientStop Color="#FF6E5CFF" Offset="0"/><GradientStop Color="#FFC14FD6" Offset="1"/>
              </LinearGradientBrush>
            </Border.Background>
          </Border>
        </Border>
        <StackPanel x:Name="Buttons" Orientation="Horizontal" HorizontalAlignment="Center" Margin="0,16,0,0" Visibility="Collapsed">
          <Button x:Name="LogBtn" Content="Открыть журнал" Padding="14,6" Margin="0,0,8,0" Background="#FF2B2B31" Foreground="White" BorderThickness="0" Cursor="Hand"/>
          <Button x:Name="OkBtn" Content="Закрыть" Padding="14,6" Background="#FF6E5CFF" Foreground="White" BorderThickness="0" Cursor="Hand"/>
        </StackPanel>
        <TextBlock Text="Floe не собирает личные данные. Погода, тексты песен, обложки и Джарвис с вашим ключом ИИ обращаются к интернету — всё отключается в Floe Studio. Подробно — PRIVACY.md. Панель-остров вместо панели задач и автозапуск — только если вы их включите; удаление всё возвращает."
                   Foreground="#FF7C7C86" FontSize="10" TextAlignment="Center" TextWrapping="Wrap" Margin="0,14,0,0"/>
        <TextBlock Text="tomscorp · MIT" Foreground="#FF5C5C64" FontSize="10.5" HorizontalAlignment="Center" Margin="0,8,0,0"/>
      </StackPanel>
    </Grid>
  </Border>
</Window>
'@
$win = [Windows.Markup.XamlReader]::Load((New-Object System.Xml.XmlNodeReader $xaml))
$status = $win.FindName('Status'); $bar = $win.FindName('Bar'); $logo = $win.FindName('Logo'); $scale = $win.FindName('LogoScale')
$buttons = $win.FindName('Buttons'); $closeBtn = $win.FindName('CloseBtn')
$logoPath = Join-Path $root 'Assets\logo.png'
if (Test-Path $logoPath) {
    $bmp = New-Object System.Windows.Media.Imaging.BitmapImage
    $bmp.BeginInit(); $bmp.UriSource = [Uri]$logoPath; $bmp.CacheOption = 'OnLoad'; $bmp.EndInit()
    $logo.Source = $bmp
}
$win.Add_MouseLeftButtonDown({ try { $win.DragMove() } catch {} })
$closeBtn.Add_Click({ $win.Close() })
$win.FindName('OkBtn').Add_Click({ $win.Close() })
$win.FindName('LogBtn').Add_Click({ $l = Join-Path $root 'build_log.txt'; if (Test-Path $l) { Start-Process notepad.exe $l } })

# скрытая сборка
$proc = Start-Process powershell.exe -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $root 'build.ps1')`"", '-Quiet') -WindowStyle Hidden -PassThru

$state = @{ target = 3.0; shown = 0.0; t = 0.0; done = $false; failed = $false }
$timer = New-Object System.Windows.Threading.DispatcherTimer
$timer.Interval = [TimeSpan]::FromMilliseconds(40)
$timer.Add_Tick({
    $state.t += 0.04
    # дыхание логотипа, как у загрузчиков
    if (-not $state.done) { $s = 1 + 0.04 * [Math]::Sin($state.t * 3.2); $scale.ScaleX = $s; $scale.ScaleY = $s }
    if (Test-Path $statusFile) {
        try {
            $line = (Get-Content $statusFile -Encoding UTF8 -ErrorAction Stop | Select-Object -Last 1)
            if ($line) {
                $p = $line -split '\|', 3
                if ($p[0] -eq 'STEP') { $status.Text = $p[2]; $state.target = [double]$p[1] }
                elseif ($p[0] -eq 'DONE') { $status.Text = 'Готово! Запускаю Floe…'; $state.target = 100; if (-not $state.done) { $state.done = $true; $state.closeAt = $state.t + 1.2 } }
                elseif ($p[0] -eq 'FAIL') {
                    if (-not $state.failed) {
                        $state.failed = $true; $state.done = $true
                        $status.Text = $p[2]; $status.Foreground = [Windows.Media.Brushes]::Salmon
                        $buttons.Visibility = 'Visible'; $closeBtn.Visibility = 'Visible'
                    }
                }
            }
        } catch {}
    }
    # полоска плавно догоняет цель и чуть ползёт вперёд, пока шаг длится (как у Discord)
    if (-not $state.done -and $state.shown -lt $state.target + 8) { $state.target += 0.012 }
    $state.shown += ($state.target - $state.shown) * 0.08
    $bar.Width = [Math]::Max(0, [Math]::Min(1, $state.shown / 100)) * 260
    if ($state.done -and -not $state.failed -and $state.t -ge $state.closeAt) { $timer.Stop(); $win.Close() }
    if ($proc.HasExited -and -not $state.done) {
        Start-Sleep -Milliseconds 300
        $last = if (Test-Path $statusFile) { Get-Content $statusFile -Encoding UTF8 | Select-Object -Last 1 } else { '' }
        if ($last -notlike 'DONE*' -and $last -notlike 'FAIL*') {
            $state.failed = $true; $state.done = $true
            $status.Text = 'Сборка остановилась. Пришлите файл build_log.txt разработчику (tomscorp).'; $status.Foreground = [Windows.Media.Brushes]::Salmon
            $buttons.Visibility = 'Visible'; $closeBtn.Visibility = 'Visible'
        }
    }
})
$timer.Start()
$win.ShowDialog() | Out-Null
