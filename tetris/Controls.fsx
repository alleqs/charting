#load "Types.fsx"
#load "Constants.fsx"
#load "Helper.fsx"

open Types
open Constants

let canMove (tetroPoss: Pos array) (board: Pos seq) =
    Array.forall (fun p -> not (Seq.contains p board)) tetroPoss

let rec calcNextMove (state: TetroState) = function 
    | Action.Right -> 
        nextTranslation (1, 0)  state
    | Action.Left  -> 
        nextTranslation (-1, 0)  state
    | Action.Down  -> 
        nextTranslation (0, 1)  state        
    | Action.SpinCW -> 
        retNextSpin 1 state
    | Action.SpinACW -> 
        retNextSpin -1 state
    | _ ->
        failwith "Não deveria estar aqui"

and private  nextTranslation ((xIncr, yIncr): Pos) (state: TetroState): Pos array * int = 
    let x, y = state.pos
    let poss = TETRO_POSS_MAP[state.tetro][state.spinIndex]
    Array.map (fun (x2, y2) -> x2 + x + xIncr, y + y2 + yIncr) poss, state.spinIndex    

and private retNextSpin (nextIdx: int) (state: TetroState): Pos array * int =
    let numCombs = TETRO_POSS_MAP[state.tetro].Length
    let nextSpinIndex = (state.spinIndex + nextIdx + numCombs) % numCombs
    let poss = TETRO_POSS_MAP[state.tetro][nextSpinIndex]
    let x, y = state.pos
    Array.map (fun (x2, y2) -> x2 + x, y2 + y) poss, nextSpinIndex        

let getShadowPoss (state: Model): Pos array = 
    let boardPoss = Map.keys state.board
    Helper.getCurrPoss state.tetro |> Seq.toArray
    |> Seq.unfold (fun poss -> Some (poss, Array.map (fun (x, y) -> x, y + 1) poss)) 
    |> Seq.takeWhile (fun poss -> canMove poss boardPoss) 
    |> Seq.tryLast 
    |> Option.defaultValue [||]   


let getViewParams (state: Model) = // projeta e valida state para uso em view (dumb view)
    let t = state.tetro
    {
        tetro = t.tetro 
        nextTetro = t.nextTetros[0]
        shadowMap = getShadowPoss state |> Seq.filter (fun (_, y) -> y >= 0) |> Seq.map (fun p -> p, Shadow t.tetro) |> Map.ofSeq
        pieceMap = Helper.getCurrPoss t |> Seq.filter (fun (_, y) -> y >= 0) |> Seq.map (fun p -> p, Piece t.tetro) |> Map.ofSeq
        board = state.board |> Map.filter (fun (_, y) _ -> y >= 0)
        status = state.status 
        level = Helper.getLevel state.scoring.clears
        score = state.scoring.score
    }

