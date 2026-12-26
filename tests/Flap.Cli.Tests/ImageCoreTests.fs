/// The pure half of `flap image`: reading PNGs, resizing, what the terminal answered, the size in cells, and the two
/// ways to draw.
module Flap.Cli.Tests.ImageCoreTests

open System
open Xunit
open Flap.Console
open Flap.Cli.Image

// ---- PNG ----------------------------------------------------------------------------------------------------

/// One small PNG of random pixels per kind: its name, the file, and its pixels as RGBA as the script that made it chose them. The
/// rows go through the five filters in turn, and the pixels are split over two IDAT chunks.
let private pngs : (string * string * string) list =
    [
      "type 0, 1 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGAQAAAAAjgGnmAAAACklEQVR42mOIYORgmsB8LaCcTQAAAApJREFUhWUFww0ADzwDT4fOQhAAAAAASUVORK5CYII=",
      "AAAA//////8AAAD///////////8AAAD/AAAA/wAAAP8AAAD///////////8AAAD/AAAA////////////AAAA/wAAAP//////AAAA/wAAAP///////////wAAAP8AAAD/////////////////AAAA////////////"
      "type 0, 2 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGAgAAAABkIBM2AAAADUlEQVR42mMIb2BUimOKcWCejuUUxgAAAA1JREFUvpVFt5bhKQMAKZME2bMDA1AAAAAASUVORK5CYII=",
      "VVVV/1VVVf9VVVX//////6qqqv8AAAD/qqqq/wAAAP+qqqr/qqqq/1VVVf///////////6qqqv///////////1VVVf9VVVX/qqqq/6qqqv8AAAD/AAAA/wAAAP//////qqqq//////+qqqr/VVVV/1VVVf8AAAD/"
      "type 0, 4 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGBAAAAADrYOaWAAAAEElEQVR42mO49iKAce/LX0wlly4wzjtGVgAAABFJREFUKzHUsByv2MCwYOUCAI96C0WzF6pIAAAAAElFTkSuQmCC",
      "3d3d/2ZmZv/u7u7/iIiI/1VVVf+7u7v/3d3d/6qqqv9mZmb/qqqq/zMzM/8RERH/d3d3/4iIiP93d3f/MzMz/6qqqv9VVVX/mZmZ/+7u7v8AAAD/ERER/7u7u/8iIiL/mZmZ/6qqqv8AAAD/qqqq/5mZmf+qqqr/"
      "type 0, 8 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGCAAAAAAukAuXAAAAFklEQVR42mPwu6Q+LYnx8aYN1s5MeSL7rYKZ4RO02gAAABdJREFUD/T1/tdl8Vzflb+RwUpOXiYMAAUdDW2IT2QtAAAAAElFTkSuQmCC",
      "Tk5O/9LS0v8nJyf/lpaW/2JiYv/j4+P/lZWV/0VFRf+AgID/w8PD/1FRUf+pqan/BAQE/7q6uv8WFhb/6Ojo/1ZWVv+6urr/ubm5/5SUlP8xMTH/4ODg/2pqav/Z2dn/ampq/zo6Ov8eHh7/Hx8f/xwcHP9WVlb/"
      "type 0, 16 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGEAAAAAB+ANfUAAAAJklEQVR42gFCAL3/AEydFO/7OH+EpJIBEjYsZFddPJuV9gLiZym05t4PGrDuMh0AAAAnSURBVGy1A4GRYUoqTi9AD58EhGfJx5NlKJthCQAQNBLYgj+Bu3waiaIaOJDWPXEAAAAASUVORK5CYII=",
      "TExM/xQUFP/7+/v/f39//6SkpP8SEhL/Pj4+/5WVlf/R0dH/ZmZm//T09P9nZ2f/e3t7/+Dg4P/S0tL/+/v7/xISEv9wcHD/19fX/+Pj4/9/f3//29vb/25ubv//////YGBg/xAQEP8SEhL/goKC/4GBgf98fHz/"
      "type 2, 8 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGCAIAAACEmcMcAAAANUlEQVR42gFgAJ//AGp21YVIphqhO84U/cYv3AFrVKwsnfVAfejWWnV5x2MCq3aV8i20FoNFGqcDRoEq86AAAAA2SURBVMGlA3jWqj1FjI+hNVqBuHp5MAR3SH0bNg3w3wi/StudWLcAxnf5zDAnOrve1OMiZJr1fgMt4GUXOqEAAAAASUVORK5CYII=",
      "anbV/4VIpv8aoTv/zhT9/8Yv3P9rVKz/l/Gh/9duif+tyP7/Jo9h/xbKQf+JHlX/7fHO/8dvAf9sUAb/gzvK/8NxG/9nUqn/8eEN/ygROf/6g0f/Fbko/wWYsf8mK+j/w2mf/8Z3+f/MMCf/Orve/9TjIv9kmvX/"
      "type 2, 16 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGEAIAAADUCR9fAAAAYklEQVR42gG6AEX/ANhNPIFVsr5CU11aSkxxpzL9D61bhGgCf1ZgAtmfpgE97Ti/+Re6Au4BhJPblnB/OQOj1cYgSjCmvkQG70ECX5Gp6+k/0asiRQM05+oY246MaIzO5knVP9/ytsYxeAwAAABjSURBVM9XAxfeQxe+r5EZUeIEIjhWAE5YppeSJY+TZLGbmOtTKATNRJ62LonWHNZF3m1bTM7oyn9D/hEIbrOhukTL5/0AvDh18qc6513M6c0joFKRSuBn0rgGv4CoXifqxbqFyEdbjdRUDEUAAAAASUVORK5CYII=",
      "2DxV/75TWv9Mp/3/rYQC/1YCn/89OPn/9yZ9/9KWtv91XAD/G6Dv/5zh4v/ISID/ua5E/90qSf9akr7/ZbMv/yfOW/+ovqf/WZkL/wott/8yUV3//Sc7/1j1cf+bz3n/+nGe/7x1p//nzM3/oJHg/9IGgP9e6rr/"
      "type 3, 1 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGAQMAAAAxNcYIAAAABlBMVEXOxg5PIuqUpCv4AAAACklEQVR42mO4wejAxMC8Il7OWgAAAApJREFUgCWAIQAAEDACY6asRgIAAAAASUVORK5CYII=",
      "TyLq/08i6v/Oxg7/TyLq/08i6v/Oxg7/TyLq/87GDv/Oxg7/zsYO/87GDv9PIur/zsYO/87GDv/Oxg7/TyLq/08i6v/Oxg7/zsYO/87GDv/Oxg7/zsYO/87GDv9PIur/zsYO/87GDv9PIur/zsYO/08i6v/Oxg7/"
      "type 3, 2 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGAgMAAAB2lbzYAAAADFBMVEVM1EIpugFP0k5umPdEok5pAAAADUlEQVR42mMwbWB8F8R0z4F5lOjIlAAAAA5JREFU3zuWh3cY7jcAAD+uB+bF2V00AAAAAElFTkSuQmCC",
      "TNRC/26Y9/8pugH/KboB/0/STv9umPf/T9JO/26Y9/9P0k7/KboB/26Y9/9M1EL/bpj3/0zUQv9P0k7/TNRC/0/STv8pugH/TNRC/ym6Af9M1EL/TNRC/ym6Af8pugH/TNRC/26Y9/8pugH/bpj3/26Y9/9P0k7/"
      "type 3, 4 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGBAMAAAD51Ul4AAAAMFBMVEVYYDbztpzTE2yCnfStKnihNROl87QpWhb/fxNmJKxGnTsAJHOMCREF9EptuH+wmMaEz6PVAAAAEElEQVR42mM4GPuBUTPXiqnmlAJzNYVY+wAAABBJREFUmyATy7lHxQw8nQ4AZTUH4Ev6wyAAAAAASUVORK5CYII=",
      "jAkR//O2nP+hNRP/BfRK/7CYxv/TE2z/ZiSs/2YkrP+l87T/BfRK/0adO/+hNRP/pfO0/1hgNv+wmMb/BfRK//9/E/9GnTv/BfRK/wX0Sv9GnTv/pfO0//9/E///fxP/0xNs/1hgNv+MCRH//38T/2YkrP+tKnj/"
      "type 3, 8 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGCAMAAAA8JaR5AAAAMFBMVEWgLFQvbIFu/zquBOloVS99MDqhl00mWw1caYYRpqi6U1duGRtSHYb8NWZGyPX9pble/pR7AAAAFklEQVR42gXBCQoAIAgEQHU3xCj6/1M7lGZku6FaCwAAABZJREFUDtWm9GdlfgmikHaILQmJvjQ+kAQIYVmprAIAAAAASUVORK5CYII=",
      "/DVm/1Idhv8vbIH/L2yB/30wOv9oVS//bhkb/yZbDf8Rpqj/JlsN/24ZG/+hl03/bhkb/1Idhv9uGRv/rgTp/yZbDf+hl03/bhkb/30wOv+hl03/oCxU/6AsVP+uBOn/oZdN/xGmqP+6U1f//aW5/y9sgf8Rpqj/"
      "type 4, 8 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGCAQAAACh8pzAAAAAJklEQVR42gFCAL3/AMlTR8Dts7YC5EUB5Q/xXWQ9XXKR2wJtEIYPcGF0qMKNkVUAAAAnSURBVLeAAx0G8xUbRJAD4MwEapvU+36iKe1CmgA9JWRRSUcasSkYyP8bZatZnHUAAAAASUVORK5CYII=",
      "ycnJU0dHR8Dt7e2ztra2AuTk5EXl5eUP1tbWbDo6OqmXl5cbKCgo9lJSUh9cXFx7qqqqCgsLC8Pf3992RkZGFURERF2SkpJ33t7eoL6+vlewsLCwhISEqxAQEE27u7tk/f398T09PSVkZGRRSUlJRxoaGrEpKSkY"
      "type 4, 16 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGEAQAAADxYkCDAAAARElEQVR42gF+AIH/AExlWh+Gux1TlyTzb4/EaxDx6ZCjAR/4R+h0aI6VhKks3ppptyBzca4GAr7r4RNG8jsgeiFkc7PjoI9Dgg8XYYMAAABFSURBVMPTA8FE8e99VYuzkJ2krZEgcTcL6fsZBPD5GmogKLJsBlwkKAbm+a5XfyfQAEQSPIMkCwKgUGkWGYtt2Y+bw7f1wT46e3YDwRsAAAAASUVORK5CYII=",
      "TExMWoaGhh2Xl5fzj4+Pa/Hx8ZAfHx9Hk5OT1RcXFwGxsbG4JCQkZt3d3SjZ2dkQkZGRZWRkZFhnZ2cpLy8vBQEBAZXZ2dkhLy8vrVZWVmYfHx8fISEhR9/f30U1NTWmra2tjURERDwkJCQCUFBQFouLi9mbm5u3"
      "type 6, 8 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGCAYAAAAL+1RLAAAARElEQVR42gF+AIH/AE656X7nV/cNY4XnqlKbUqGZoWv3AZWJvFQMqLtUwilqiTu2IeZjS3BmAilACSdBrB2FTLxQLX7AALFSgxacyhoAAABFSURBVKT0A2BLUAYw6xf5agqFbW+QSpKUX1cLBE6A4PBAElev8Y+o7d1dkl6UQsUwALx0U9uRP6sSeV71drXY4dU//QbcWs87VNPtgRUAAAAASUVORK5CYII=",
      "TrnpfudX9w1jheeqUptSoZmha/eVibxUoTF3qGNa4TGeEAIXAVtyfb7JxXvi3ZQtrxYxXhzQAshT3hZxv6+yQwCxujHBbfq03S7IUCzlxmsNL5IzQEHp4LLQos2eyjSuwCf53rx0U9uRP6sSeV71drXY4dU//Qbc"
      "type 6, 16 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGEAYAAABba4gIAAAAgElEQVR42gH2AAn/ALcc8GyPmmTqSD2qibhETj2Hu/foRY368cUs9FKyFxBL3qiCOF+2WiABCQrrRJwSQ84O9hbH2wlrPzhDoGow2Tj8J8zrw3XyOm6cN1WVHP1c1wJqDQf1hD8QvkIdY3KLrLUREkLPEmA9EQwxWCZ5a+mvVDEszG8E0YJR1n4AAACBSURBVARUA04XuBgNT4ObrN56mRSh4mxBQn8z5WQW0yiRvhNrxIGkZcBzl4120qIE0FUYrvRAqhPNWS260HhlqfSDZcyGFMT6JgcKZaDnX9SPQ2LnhS62OQBS7sfgQiFeJWDRJMUkgZzKD+4pROvzMB8DpI6th3pkvmAPO7qC0Mw8JV1xI7stMusAAAAASUVORK5CYII=",
      "t/CPZEiquE6H90X6xfSyEN6CX1oJ65xDFwF3rk+hp+Z2jBwgEuE4fHPyIFNZZAJjYXAH96eyh89DrTyAhzEdrBzEI2l/GfrGuyMrS+TbwDdXSRFW6fHhu91+gIoDiMuqkj1QYFLHQl5gJCScDynrMAOOh2RgO4LM"
      "interlaced RGB",
      "iVBORw0KGgoAAAANSUhEUgAAAAkAAAAJCAIAAAEY9KHRAAAAiElEQVR42gEGAfn+AIqLA+a6pwGZ7VWYphMCVFaqA1GA+gSK/1VWWLan3G4AU/uv7qVBAdCM57U6yAKRRFuuTgEDzFVhYGF6uRy8DxC3sF9TBPNc52fTLTtsYPC1InV7bwA0zLlh+30Qa2BXutwB8Oqa74B4HUBxHiNTAh5Nq0Y8crLX/wSNBANpXJqbgH3ASgAAAIlJREFUBTX+BvX78jgE6PwkKgtxZQOKLPDrACfr+IuFTjmC4PrqK4m/MpoEUcRaxPZbEKNwfAHgu8stC3Y5K486ZRM5ZlGjj2fy1WHFb2ruTWoCVHcygAv+ge4fZf0QoNZ/MtlGFHfJcmBFHsocAwZqivb4qB/7amKYUn364BXx7qmNI5pxehhPrRbfelOFY4CjAAAAAElFTkSuQmCC",
      "iosD/zTMuf9T+6//Yft9/1RWqv8Qa2D/7qVB/1e63P/muqf/J+v4/4uFTv85guD/+uor/4m/Mv+aBFH/xFrE//ZbEP+jcHz/zFVh//Dqmv/Gi6r/32oS/xxhEf/8qoP/HUC//xrN1v++f7L/4LvL/w3GQf9G8dD/gFbj/7m8NP9cS5v/TiD8/xOPZv8B3ND/iv9V/w43Rf/QjOf/JaaE/+BXC/+ugYL/hcav/x5a2v+HM3n/NDL9/43RP//H3+//5VPz/1mSs/+OJOH/YpfF/4Xvq/8fpuz/v7FI/3B3vP8mhNf/5ZPV/1fNcf/HkKD/R4Lh/21n9f8z/VD/IIMI/0yiy/+ou0f/KB/v/71Ssf+6LLf/N+7h//hfQP+j0UP/me1V/1hz4P9h0EL/D55R/3urT/90odv/MxSw/5lX4P8xk2j/"
      "interlaced palette, 2 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAADAgMAAAFRXx39AAAADFBMVEVXI6EvD0VGJFqGVxj8a7KoAAAAC0lEQVR42mNoYDzA1MDcwe53N0gAAAAMSURBVLKBwYDRywwAH1YDtGEr4u4AAAAASUVORK5CYII=",
      "RiRa/0YkWv9GJFr/hlcY/4ZXGP8vD0X/VyOh/0YkWv9GJFr/RiRa/0YkWv9XI6H/VyOh/4ZXGP9GJFr/"
      "interlaced, one pixel",
      "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAFoEvQfAAAABklEQVR42mNg2KGdtr4wAAAAB0lEQVTYCgAC9AFfiurbwwAAAABJRU5ErkJggg==",
      "ALghhQ=="
      "transparent grey, 4 bits",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGBAAAAADrYOaWAAAAAnRSTlMAB+j3WJsAAAAQSURBVHjaY6jTv8D4nluMqez8AuZeixmdAAAAEUlEQVT9y81YatwmMNyoKwAAa74JMXdQXCgAAAAASUVORK5CYII=",
      "d3d3AO7u7v8iIiL//////93d3f/u7u7///////////+qqqr/ERER/2ZmZv9VVVX/zMzM/5mZmf+7u7v//////xEREf+IiIj/RERE/93d3f9mZmb/3d3d/7u7u/8zMzP/ZmZm/93d3f+IiIj/d3d3AO7u7v93d3cA"
      "transparent RGB",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGCAIAAACEmcMcAAAABnRSTlMACgAUAB7FNin/AAAANUlEQVR42gFgAJ//AAoUHvVKzjJ1dVRWVSKIQAGHbZiiv0GgvLkAhJL8d8UCcB8AjTaylxDfmY2AGFoyLBMAAAA2SURBVGbTA4EqOZ+KhOGE3ls2a0YCsgRRsNuN9Ud81p7jxx89K6AAw4sKqcJvy5lF2lCaChQev+0qdjFCi1kAAAAASUVORK5CYII=",
      "ChQeAPVKzv8ydXX/VFZV/yKIQP+HbZj/KSzZ/8nokv/JbCT/xePp//eMmP+2Yov/YPhx/2L5pP/dSbz//HCF/3jzDP9NeRz/su/L/w2edf9NIGD/2mVT/1Y78f+VQBD/Smuw/8OLCv+pwm//y5lF/9pQmv8KFB4A"
      "palette with transparency",
      "iVBORw0KGgoAAAANSUhEUgAAAAUAAAAGAgMAAAB2lbzYAAAADFBMVEUxhcrIi2NfoSKDD5BKHmUPAAAAAnRSTlMAgJsrThgAAAANSURBVHjaY/h5gHGfE5MxA3M4D9BtAAAADUlEQVShD0vTVYbCBgA5wAX8ShRCzwAAAABJRU5ErkJggg==",
      "gw+Q/4MPkP9foSL/yItjgIMPkP9foSL/gw+Q/4MPkP9foSL/MYXKAIMPkP+DD5D/MYXKAMiLY4AxhcoAgw+Q/1+hIv9foSL/yItjgIMPkP/Ii2OAX6Ei/1+hIv+DD5D/yItjgMiLY4CDD5D/MYXKAMiLY4BfoSL/"
    ]

let private fixture (name: string) : byte[] =
    pngs |> List.pick (fun (n, png, _) -> if n = name then Some(Convert.FromBase64String png) else None)

let kinds : TheoryData<string> =
    let data = TheoryData<string>()
    for name, _, _ in pngs do data.Add name
    data

[<Theory; MemberData(nameof kinds)>]
let ``a PNG decodes to its pixels`` (name: string) =
    let expected = pngs |> List.pick (fun (n, _, rgba) -> if n = name then Some(Convert.FromBase64String rgba) else None)

    match Png.decode (fixture name) with
    | Error e -> Assert.Fail e
    | Ok b ->
        Assert.Equal(Ok(b.Width, b.Height), Png.size (fixture name))
        Assert.Equal<byte[]>(expected, b.Rgba)

let private rgb = fixture "type 2, 8 bits"

let private failure (data: byte[]) : string =
    match Png.decode data with
    | Ok _ -> "decoded"
    | Error e -> e

[<Fact>]
let ``something else than a PNG says so`` () =
    let reason = "not a PNG image (no other format can be drawn)"
    for data in [ [||]; [| 0xFFuy; 0xD8uy; 0xFFuy; 0xE0uy |]; Array.zeroCreate 100 ] do
        Assert.Equal(reason, failure data)
        Assert.Equal(Error reason, Png.size data)

[<Fact>]
let ``a PNG cut off anywhere is an error, never an exception`` () =
    // the last 12 bytes are the IEND chunk, which can be missed
    for length in 8 .. rgb.Length - 13 do
        Assert.Equal("the PNG is damaged or incomplete", failure (Array.sub rgb 0 length))

[<Fact>]
let ``a changed byte is an error or other pixels, never an exception`` () =
    for name, _, _ in pngs do
        let png = fixture name
        for i in 0 .. png.Length - 1 do
            // the size bytes are left alone: they would only make a large, empty image
            if i < 16 || i > 23 then
                let changed = Array.copy png
                changed.[i] <- changed.[i] ^^^ 0xFFuy
                Png.decode changed |> ignore

[<Fact>]
let ``an image that claims too many pixels is refused before it is unpacked`` () =
    let huge = Array.copy rgb
    huge.[16] <- 0x00uy
    huge.[17] <- 0xFFuy
    huge.[21] <- 0xFFuy
    Assert.StartsWith("the image is too large to draw (", failure huge)

// ---- resizing -----------------------------------------------------------------------------------------------

[<Fact>]
let ``resizing averages, and transparent pixels do not darken their neighbours`` () =
    let b = { Width = 2; Height = 1; Rgba = [| 200uy; 100uy; 50uy; 255uy; 0uy; 0uy; 0uy; 0uy |] }
    Assert.Equal<byte[]>([| 200uy; 100uy; 50uy; 128uy |], (Bitmap.resize 1 1 b).Rgba)

[<Fact>]
let ``a pixel shared by two new ones counts for its share in each`` () =
    let grey v = [| v; v; v; 255uy |]
    let b = { Width = 3; Height = 1; Rgba = Array.concat [ grey 0uy; grey 90uy; grey 240uy ] }
    Assert.Equal<byte[]>(Array.concat [ grey 30uy; grey 190uy ], (Bitmap.resize 2 1 b).Rgba)

[<Fact>]
let ``resizing up repeats pixels`` () =
    let b = { Width = 1; Height = 1; Rgba = [| 1uy; 2uy; 3uy; 255uy |] }
    Assert.Equal<byte[]>([| 1uy; 2uy; 3uy; 255uy; 1uy; 2uy; 3uy; 255uy |], (Bitmap.resize 1 2 b).Rgba)

// ---- what the terminal answered -----------------------------------------------------------------------------

let private da1 = "\u001b[?62;4;22c"
let private yes = "\u001b_Gi=31;OK\u001b\\"

[<Fact>]
let ``a Kitty terminal's answer`` () =
    Assert.Equal({ Complete = true; Kitty = true; Cell = Some(9, 20) }, Graphics.parse (yes + "\u001b[6;20;9t" + da1))

[<Fact>]
let ``a terminal that only says what it is has no Kitty graphics`` () =
    Assert.Equal({ Complete = true; Kitty = false; Cell = None }, Graphics.parse da1)

[<Fact>]
let ``an error, or an answer about another image, is not a yes`` () =
    Assert.False((Graphics.parse ("\u001b_Gi=31;ENOTSUPPORTED:no\u001b\\" + da1)).Kitty)
    Assert.False((Graphics.parse ("\u001b_Gi=7;OK\u001b\\" + da1)).Kitty)

[<Fact>]
let ``no answer, half an answer and keys typed meanwhile`` () =
    Assert.Equal({ Complete = false; Kitty = false; Cell = None }, Graphics.parse "")
    Assert.Equal({ Complete = false; Kitty = true; Cell = None }, Graphics.parse (yes + "\u001b[6;20;9"))
    Assert.Equal({ Complete = true; Kitty = true; Cell = Some(9, 20) }, Graphics.parse ("ls\r" + yes + "\u001b[A\u001b[6;20;9tq" + da1))

[<Fact>]
let ``a cell size of zero is no answer`` () =
    Assert.Equal(None, (Graphics.parse ("\u001b[6;0;0t" + da1)).Cell)

[<Fact>]
let ``the answer is complete at the end of the last one`` () =
    Assert.False(Graphics.isComplete (yes + "\u001b[?62;4"))
    Assert.False(Graphics.isComplete "c")
    Assert.True(Graphics.isComplete (yes + da1))

// ---- the size in cells --------------------------------------------------------------------------------------

[<Theory>]
[<InlineData(80, 160, 10, 10)>] // its own size
[<InlineData(1600, 800, 80, 20)>] // too wide
[<InlineData(400, 1600, 12, 23)>] // too tall
[<InlineData(1, 1, 1, 1)>]
[<InlineData(10000, 1, 80, 1)>]
[<InlineData(1, 10000, 1, 23)>]
let ``an image fits 80 by 23 cells of 8 by 16 pixels in proportion`` (width: int, height: int, cols: int, rows: int) =
    Assert.Equal((cols, rows), Graphics.fit (8, 16) (80, 23) (width, height))

// ---- drawing ------------------------------------------------------------------------------------------------

[<Fact>]
let ``a small PNG is one Kitty sequence`` () =
    Assert.Equal("\u001b_Ga=T,f=100,t=d,C=1,c=3,r=2,q=2,m=0;AQID\u001b\\", Kitty.draw 3 2 [| 1uy; 2uy; 3uy |])

[<Theory>]
[<InlineData(3072, 1)>] // exactly 4096 characters
[<InlineData(3073, 2)>]
[<InlineData(9000, 3)>]
let ``a larger PNG is sent in chunks of at most 4096 characters`` (size: int, count: int) =
    let png = Array.init size byte
    let parts = (Kitty.draw 3 2 png).Split("\u001b\\", StringSplitOptions.RemoveEmptyEntries)
    let bodies = parts |> Array.map (fun p -> p.Substring(p.IndexOf ';' + 1))
    Assert.Equal(count, parts.Length)
    Assert.All(bodies, fun b -> Assert.True(b.Length <= 4096 && b.Length % 4 = 0))
    Assert.Equal<byte[]>(png, Convert.FromBase64String(String.concat "" bodies))
    parts |> Array.iteri (fun i p ->
        Assert.Equal((i = 0), p.Contains "a=T")
        Assert.Contains((if i = count - 1 then "q=2,m=0;" else "q=2,m=1;"), p))

[<Fact>]
let ``half-blocks: both pixels, one, none, and a run that shares its colours`` () =
    let red, blue, none = [| 255uy; 0uy; 0uy; 255uy |], [| 0uy; 0uy; 255uy; 255uy |], [| 0uy; 0uy; 0uy; 0uy |]
    let b = { Width = 5; Height = 2; Rgba = Array.concat [ red; red; red; none; none; blue; blue; none; blue; none ] }
    let fg, bg = "38;2;", "48;2;"
    let sgr (codes: string) (text: string) = "\u001b[" + codes + "m" + text + "\u001b[0m"
    Assert.Equal<string list>(
        [ sgr (fg + "255;0;0;" + bg + "0;0;255") "▀▀" + sgr (fg + "255;0;0") "▀" + sgr (fg + "0;0;255") "▄" + " " ],
        Blocks.draw TrueColour 5 1 b
    )
