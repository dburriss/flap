module Flap.Console.Tests.FigletRenderingTests

// Expected strings generated with the real `figlet` tool (FIGlet 2.2.5, built from github.com/cmatsuoka/figlet) from the
// original, untrimmed font files: figlet -d <fonts> -f <font> [-W | -k | -S] -w 1000 -- <text>. Lines are not trimmed.

open Xunit
open Flap.Console

let private lines (s: string) = s.Split('\n') |> List.ofArray

let private check (expected: string list) (actual: string) =
    Assert.Equal<string list>(expected, lines actual)

[<Fact>]
let ``standard draws Hi as figlet does`` () =
    check
        [ " _   _ _ "
          "| | | (_)"
          "| |_| | |"
          "|  _  | |"
          "|_| |_|_|"
          "         " ]
        (Figlet.render Figlet.standard "Hi")

[<Fact>]
let ``standard draws Flap as figlet does`` () =
    check
        [ " _____ _             "
          "|  ___| | __ _ _ __  "
          "| |_  | |/ _` | '_ \\ "
          "|  _| | | (_| | |_) |"
          "|_|   |_|\\__,_| .__/ "
          "              |_|    " ]
        (Figlet.render Figlet.standard "Flap")

[<Fact>]
let ``small draws Hi as figlet does`` () =
    check
        [ " _  _ _ "
          "| || (_)"
          "| __ | |"
          "|_||_|_|"
          "        " ]
        (Figlet.render Figlet.small "Hi")

[<Fact>]
let ``small draws Flap as figlet does`` () =
    check
        [ " ___ _           "
          "| __| |__ _ _ __ "
          "| _|| / _` | '_ \\"
          "|_| |_\\__,_| .__/"
          "           |_|   " ]
        (Figlet.render Figlet.small "Flap")

[<Fact>]
let ``mini draws Hi as figlet does`` () =
    check
        [ "     "
          "|_|o "
          "| || "
          "     " ]
        (Figlet.render Figlet.mini "Hi")

[<Fact>]
let ``mini draws Flap as figlet does`` () =
    check
        [ " _        "
          "|_| _.._  "
          "| |(_||_) "
          "      |   " ]
        (Figlet.render Figlet.mini "Flap")

[<Fact>]
let ``digital draws Hi as figlet does`` () =
    check
        [ "+-+-+"
          "|H|i|"
          "+-+-+" ]
        (Figlet.render Figlet.digital "Hi")

[<Fact>]
let ``digital draws Flap as figlet does`` () =
    check
        [ "+-+-+-+-+"
          "|F|l|a|p|"
          "+-+-+-+-+" ]
        (Figlet.render Figlet.digital "Flap")

[<Fact>]
let ``lean draws Hi as figlet does`` () =
    check
        [ "                   "
          "    _/    _/  _/   "
          "   _/    _/        "
          "  _/_/_/_/  _/     "
          " _/    _/  _/      "
          "_/    _/  _/       "
          "                   "
          "                   " ]
        (Figlet.render Figlet.lean "Hi")

[<Fact>]
let ``lean draws Flap as figlet does`` () =
    check
        [ "                                     "
          "    _/_/_/_/  _/                     "
          "   _/        _/    _/_/_/  _/_/_/    "
          "  _/_/_/    _/  _/    _/  _/    _/   "
          " _/        _/  _/    _/  _/    _/    "
          "_/        _/    _/_/_/  _/_/_/       "
          "                       _/            "
          "                      _/             " ]
        (Figlet.render Figlet.lean "Flap")

[<Fact>]
let ``big draws Hi as figlet does`` () =
    check
        [ " _    _ _ "
          "| |  | (_)"
          "| |__| |_ "
          "|  __  | |"
          "| |  | | |"
          "|_|  |_|_|"
          "          "
          "          " ]
        (Figlet.render Figlet.big "Hi")

[<Fact>]
let ``big draws Flap as figlet does`` () =
    check
        [ " ______ _             "
          "|  ____| |            "
          "| |__  | | __ _ _ __  "
          "|  __| | |/ _` | '_ \\ "
          "| |    | | (_| | |_) |"
          "|_|    |_|\\__,_| .__/ "
          "               | |    "
          "               |_|    " ]
        (Figlet.render Figlet.big "Flap")

[<Fact>]
let ``script draws Hi as figlet does`` () =
    check
        [ " ,        "
          "/|   | o  "
          " |___|    "
          " |   |\\|  "
          " |   |/|_/"
          "          "
          "          " ]
        (Figlet.render Figlet.script "Hi")

[<Fact>]
let ``script draws Flap as figlet does`` () =
    check
        [ " ______ _             "
          "(_) |  | |            "
          "   _|_ | |  __,    _  "
          "  / | ||/  /  |  |/ \\_"
          " (_/   |__/\\_/|_/|__/ "
          "                /|    "
          "                \\|    " ]
        (Figlet.render Figlet.script "Flap")

[<Fact>]
let ``slant draws Hi as figlet does`` () =
    check
        [ "    __  ___ "
          "   / / / (_)"
          "  / /_/ / / "
          " / __  / /  "
          "/_/ /_/_/   "
          "            " ]
        (Figlet.render Figlet.slant "Hi")

[<Fact>]
let ``slant draws Flap as figlet does`` () =
    check
        [ "    ________          "
          "   / ____/ /___ _____ "
          "  / /_  / / __ `/ __ \\"
          " / __/ / / /_/ / /_/ /"
          "/_/   /_/\\__,_/ .___/ "
          "             /_/      " ]
        (Figlet.render Figlet.slant "Flap")

[<Fact>]
let ``banner draws Hi as figlet does`` () =
    check
        [ "#     #   "
          "#     # # "
          "#     # # "
          "####### # "
          "#     # # "
          "#     # # "
          "#     # # "
          "          " ]
        (Figlet.render Figlet.banner "Hi")

[<Fact>]
let ``banner draws Flap as figlet does`` () =
    check
        [ "#######                      "
          "#       #        ##   #####  "
          "#       #       #  #  #    # "
          "#####   #      #    # #    # "
          "#       #      ###### #####  "
          "#       #      #    # #      "
          "#       ###### #    # #      "
          "                             " ]
        (Figlet.render Figlet.banner "Flap")

[<Fact>]
let ``standard in full width mode draws AVA To as figlet does`` () =
    check
        [ "     _     __     __     _        _____         "
          "    / \\    \\ \\   / /    / \\      |_   _|   ___  "
          "   / _ \\    \\ \\ / /    / _ \\       | |    / _ \\ "
          "  / ___ \\    \\ V /    / ___ \\      | |   | (_) |"
          " /_/   \\_\\    \\_/    /_/   \\_\\     |_|    \\___/ "
          "                                                " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.FullWidth }) Figlet.standard "AVA To")

[<Fact>]
let ``standard in fitting mode draws AVA To as figlet does`` () =
    check
        [ "    _ __     __ _      _____      "
          "   / \\\\ \\   / // \\    |_   _|___  "
          "  / _ \\\\ \\ / // _ \\     | | / _ \\ "
          " / ___ \\\\ V // ___ \\    | || (_) |"
          "/_/   \\_\\\\_//_/   \\_\\   |_| \\___/ "
          "                                  " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.Fitting }) Figlet.standard "AVA To")

[<Fact>]
let ``standard in smushing mode draws AVA To as figlet does`` () =
    check
        [ "    ___     ___      _____     "
          "   / \\ \\   / / \\    |_   _|__  "
          "  / _ \\ \\ / / _ \\     | |/ _ \\ "
          " / ___ \\ V / ___ \\    | | (_) |"
          "/_/   \\_\\_/_/   \\_\\   |_|\\___/ "
          "                               " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.Smushing }) Figlet.standard "AVA To")

[<Fact>]
let ``slant in full width mode draws AVA To as figlet does`` () =
    check
        [ "    ___  _    __    ___          ______       "
          "   /   || |  / /   /   |        /_  __/  ____ "
          "  / /| || | / /   / /| |         / /    / __ \\"
          " / ___ || |/ /   / ___ |        / /    / /_/ /"
          "/_/  |_||___/   /_/  |_|       /_/     \\____/ "
          "                                              " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.FullWidth }) Figlet.slant "AVA To")

[<Fact>]
let ``slant in fitting mode draws AVA To as figlet does`` () =
    check
        [ "    ___  _    __ ___       ______     "
          "   /   || |  / //   |     /_  __/____ "
          "  / /| || | / // /| |      / /  / __ \\"
          " / ___ || |/ // ___ |     / /  / /_/ /"
          "/_/  |_||___//_/  |_|    /_/   \\____/ "
          "                                      " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.Fitting }) Figlet.slant "AVA To")

[<Fact>]
let ``slant in smushing mode draws AVA To as figlet does`` () =
    check
        [ "    ___ _    _____       ______    "
          "   /   | |  / /   |     /_  __/___ "
          "  / /| | | / / /| |      / / / __ \\"
          " / ___ | |/ / ___ |     / / / /_/ /"
          "/_/  |_|___/_/  |_|    /_/  \\____/ "
          "                                   " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.Smushing }) Figlet.slant "AVA To")

[<Fact>]
let ``banner in full width mode draws AVA To as figlet does`` () =
    check
        [ "    #     #     #     #         #######         "
          "   # #    #     #    # #           #      ####  "
          "  #   #   #     #   #   #          #     #    # "
          " #     #  #     #  #     #         #     #    # "
          " #######   #   #   #######         #     #    # "
          " #     #    # #    #     #         #     #    # "
          " #     #     #     #     #         #      ####  "
          "                                                " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.FullWidth }) Figlet.banner "AVA To")

[<Fact>]
let ``banner in fitting mode draws AVA To as figlet does`` () =
    check
        [ "   #    #     #    #       #######        "
          "  # #   #     #   # #         #     ####  "
          " #   #  #     #  #   #        #    #    # "
          "#     # #     # #     #       #    #    # "
          "#######  #   #  #######       #    #    # "
          "#     #   # #   #     #       #    #    # "
          "#     #    #    #     #       #     ####  "
          "                                          " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.Fitting }) Figlet.banner "AVA To")

[<Fact>]
let ``banner in smushing mode draws AVA To as figlet does`` () =
    check
        [ "   #   #     #   #     #######       "
          "  # #  #     #  # #       #    ####  "
          " #   # #     # #   #      #   #    # "
          "#     ##     ##     #     #   #    # "
          "####### #   # #######     #   #    # "
          "#     #  # #  #     #     #   #    # "
          "#     #   #   #     #     #    ####  "
          "                                     " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.Smushing }) Figlet.banner "AVA To")

[<Fact>]
let ``small in full width mode draws AVA To as figlet does`` () =
    check
        [ "    _    __   __    _       _____       "
          "   /_\\   \\ \\ / /   /_\\     |_   _|  ___ "
          "  / _ \\   \\ V /   / _ \\      | |   / _ \\"
          " /_/ \\_\\   \\_/   /_/ \\_\\     |_|   \\___/"
          "                                        " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.FullWidth }) Figlet.small "AVA To")

[<Fact>]
let ``small in fitting mode draws AVA To as figlet does`` () =
    check
        [ "   _ __   __ _     _____     "
          "  /_\\\\ \\ / //_\\   |_   _|___ "
          " / _ \\\\ V // _ \\    | | / _ \\"
          "/_/ \\_\\\\_//_/ \\_\\   |_| \\___/"
          "                             " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.Fitting }) Figlet.small "AVA To")

[<Fact>]
let ``small in smushing mode draws AVA To as figlet does`` () =
    check
        [ "   ___   ___     _____    "
          "  /_\\ \\ / /_\\   |_   _|__ "
          " / _ \\ V / _ \\    | |/ _ \\"
          "/_/ \\_\\_/_/ \\_\\   |_|\\___/"
          "                          " ]
        (Figlet.renderWith (FigletOptions.defaults |> fun o -> { o with FigletMode = FigletMode.Smushing }) Figlet.small "AVA To")

