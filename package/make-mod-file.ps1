# Writes TimeLightSwordSparksShaders.mod: an empty Kenshi FCS data file (format 16, no records).
param([string]$Out = "TimeLightSwordSparksShaders.mod")
$ms = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter($ms)
function Put([string]$s) { $b = [System.Text.Encoding]::UTF8.GetBytes($s); $bw.Write([int]$b.Length); $bw.Write($b) }
$bw.Write([int]16)
$bw.Write([int]2)
Put "Kenshi Live Show"
Put "TimeLight Sword Sparks Shaders 1.0.0: Vulkan HDR analytic sword-clash sparks, realistic forged-steel and electric flashes, carbon micro-forks, ground ricochets, dynamic 3D lights, and optional live WebGUI for MeitouClient 0.24.x / 0.25.x / 0.26.x. Settings > Mods or console: sparks. GPL-3.0-or-later."
Put ""
Put ""
$bw.Write([int]0)
$bw.Write([int]0)
$bw.Flush()
[System.IO.File]::WriteAllBytes($Out, $ms.ToArray())
Write-Output ("wrote " + $Out + " (" + $ms.Length + " bytes)")
