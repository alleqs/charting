#load "Helper.fsx"


open Types

let private SCORE_MAP = [1, 100; 2, 300; 3, 500; 4, 800] |> Map.ofSeq

let updateSocoring scoring clears : Scoring = 
    if clears = 0 
    then scoring
    else
        let level = Helper.getLevel scoring.clears
        {clears = scoring.clears + clears; score = scoring.score + SCORE_MAP[clears] * (level + 1)}

let getInitScoring () = 
    {
        clears = 0
        score = 0
    }

// let period (score: int) = 
//     max 150 (float TICK * 0.92 ** (float score / 500.) |> int )

let period (scoring: Scoring) : int = 
    let level = Helper.getLevel scoring.clears
    ( match level with
    | _ when level <= 5 -> (48. - float level * 5.) / 60.
    | 6 -> 18. / 60.
    | 7 -> 14. / 60.
    | 8 | 9 -> 6. / 60.
    | 10 | 11 | 12 -> 5. / 60.
    | 12 | 14 | 15 -> 4. / 60.
    | 16 | 18 -> 3. / 60.
    | _ when level <= 28 -> 2. / 60.
    | _ -> 1. / 60. ) |> ( * ) 1000. |> System.Math.Round |> int

