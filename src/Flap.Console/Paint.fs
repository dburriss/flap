namespace Flap.Console

/// One-call `string -> string` helpers. They always emit ANSI codes; use `Style.renderIf` to honour capability detection.
module Paint =

    let private paint (c: Color) (text: string) = Style.render (Style.fg c Style.empty) text

    let black text = paint Black text
    let red text = paint Red text
    let green text = paint Green text
    let yellow text = paint Yellow text
    let blue text = paint Blue text
    let magenta text = paint Magenta text
    let cyan text = paint Cyan text
    let white text = paint White text
    let bold text = Style.render (Style.bold Style.empty) text
    let underline text = Style.render (Style.underline Style.empty) text
    let dim text = Style.render (Style.dim Style.empty) text
    let italic text = Style.render (Style.italic Style.empty) text
    let inverse text = Style.render (Style.inverse Style.empty) text
    let strikethrough text = Style.render (Style.strikethrough Style.empty) text
