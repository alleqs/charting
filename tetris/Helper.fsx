#load "Types.fsx"
#load "Constants.fsx"

open Types
open Constants
open System.Collections.Generic

let randomTetros (): Tetro list = List.randomShuffle allTetros


let private initBoardSeq (): seq<Pos * Cell> = 
    [ 
        yield! Seq.init (ROWS + 2) (fun i -> (0, i - 2), Wall)
        yield! Seq.init (ROWS + 2) (fun i -> (COLS + 1, i - 2), Wall)
        yield! Seq.init (COLS + 2) (fun i -> (i, ROWS), Wall)
    ] 

let initBoard (): CellMap = 
    initBoardSeq () |> Map.ofSeq


let rec checkClear (board: CellMap): CellMap * int =
    let clearRows = 
        board 
        |> Map.keys
        |> Seq.filter (fun (_, y) -> y < ROWS)
        |> Seq.countBy snd
        |> Seq.filter (fun (_, count) -> count = COLS + 2)
        |> Seq.map fst
        |> Seq.sort

    let newBoard = HashSet<Pos * Cell> (Map.toSeq board)
    for row in clearRows do
        let clearPoss = Seq.filter (extractY >> (=) row) newBoard
        newBoard.ExceptWith clearPoss
        Seq.filter (fun ((_, y), _) -> y < row) newBoard 
        |> Seq.sortByDescending extractY
        |> Seq.iter (fun ((x, y), c) -> 
                            newBoard.Add ((x, y + 1), c) |> ignore
                            newBoard.Remove ((x, y), c) |> ignore )

    Set.union (Set.ofSeq newBoard) (Set.ofSeq <| initBoardSeq ()) |> Map.ofSeq, Seq.length clearRows

and private extractY = fst >> snd 

let spawnTetro (state: TetroState)  (newNextTetros: Tetro list): TetroState = 
    match state.nextTetros with 
    | [] -> failwith "Isso não deveria acontecer"
    | tetro::[] -> { state with tetro=tetro; nextTetros=newNextTetros; pos=INIT_TETRO_POS; spinIndex=0}
    | tetro::nextTetros ->  { state with tetro=tetro; nextTetros=nextTetros; pos=INIT_TETRO_POS; spinIndex=0}

let getCurrPoss (state: TetroState): Pos seq =
    let x, y = state.pos
    let poss = TETRO_POSS_MAP[state.tetro][state.spinIndex]
    Seq.map(fun (x2, y2) -> x2 + x, y + y2) poss 

let getLevel clears = clears / 10




