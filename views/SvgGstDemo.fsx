#r "nuget: Magick.NET-Q8-AnyCPU, 14.6.0"

open System.Diagnostics
open System.Text
open ImageMagick

let W, H = 360, 630

// ---- a view como funcao pura: estado -> SVG (texto declarativo) ----
let svgFrame (poss: (int * int) list) (board: (int * int) list) =
    let cell = 30
    let rect color (x, y) =
        $"""<rect x="{x * cell}" y="{y * cell}" width="{cell - 2}" height="{cell - 2}" fill="{color}" rx="4"/>"""
    let cells =
        [ yield! board |> List.map (rect "gray")
          yield! poss |> List.map (rect "red") ]
        |> String.concat "\n"
    $"""<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}">
<rect width="100%%" height="100%%" fill="#101010"/>
{cells}
</svg>"""

// ---- rasterizacao: SVG -> RGB cru ----
let rasterize (svg: string) : byte array =
    let settings = MagickReadSettings(Format = MagickFormat.Svg)
    use img = new MagickImage(Encoding.UTF8.GetBytes svg, settings)
    img.Depth <- 8u
    img.ToByteArray MagickFormat.Rgb

// ---- janela: gstreamer lendo do stdin ----
let gst =
    ProcessStartInfo(
        "gst-launch-1.0",
        $"fdsrc fd=0 ! rawvideoparse width={W} height={H} format=rgb framerate=10/1 ! videoconvert ! autovideosink sync=false",
        RedirectStandardInput = true, UseShellExecute = false)
    |> Process.Start

let show svg =
    let bytes = rasterize svg
    gst.StandardInput.BaseStream.Write(bytes, 0, bytes.Length)
    gst.StandardInput.BaseStream.Flush()

// ---- anima uma peca caindo, medindo o custo por frame ----
let board = [ for x in 0 .. 11 -> (x, 20) ]
let sw = Stopwatch.StartNew()
for y in 0 .. 19 do
    show (svgFrame [ (5, y); (6, y); (5, y + 1) ] board)
    System.Threading.Thread.Sleep 60
sw.Stop()
printfn "20 frames (svg+raster+pipe) em %dms => %.1f ms/frame alem do sleep"
    sw.ElapsedMilliseconds (float (sw.ElapsedMilliseconds - 20L * 60L) / 20.0)

gst.StandardInput.Close()
gst.WaitForExit 3000 |> ignore


