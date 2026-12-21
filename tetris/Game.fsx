#load "Utils.fsx"
#load "Types.fsx"
#load "Constants.fsx"
#load "Helper.fsx"
#load "Scoring.fsx"
#load "Controls.fsx"

open Types
open Constants
open Scoring
open Controls

// Logica pura do jogo, compartilhada por todos os "motores" (Agents,
// SafeAgent, FRP vanilla, FRP AsyncSeq, Elmish...): nenhum deles deve
// ter sua propria copia de update/getInitState.
let isNotGameOver (tetroPoss: Pos seq) = Seq.forall (fun (_, y) -> y >= 0) tetroPoss

let update (msg: Msg) (state: Model): Model =
    match msg with
    | Tick tetros ->
        if state.status = Paused then state
        else
            let virtualPoss, virtualIdx = calcNextMove state.tetro Action.Down
            if canMove virtualPoss (Map.keys state.board) then
                {state with tetro.pos=virtualPoss[0]; tetro.spinIndex=virtualIdx}
            else
                let tetroPoss = Helper.getCurrPoss state.tetro
                if isNotGameOver tetroPoss then
                    let tetroMap = tetroPoss |> Seq.map (fun pos -> pos, Piece state.tetro.tetro) |> Map.ofSeq
                    let newBoard, clears = Helper.checkClear <| Utils.mergeMaps tetroMap state.board
                    {state with tetro= Helper.spawnTetro state.tetro tetros; board=newBoard; scoring=updateSocoring state.scoring clears}
                else
                    {state with status=GameOver}

    | KeyPressed action when action = Action.Pause ->
        {state with status = if state.status = Paused then Running else Paused}

    | KeyPressed action ->
        if action = Action.Quit then {state with status=Quit}
        elif state.status = Paused then state
        else
            let virtualPoss, virtualIdx = calcNextMove state.tetro action
            if canMove virtualPoss (Map.keys state.board) then
                {state with tetro.pos=virtualPoss[0]; tetro.spinIndex=virtualIdx}
            else
                state

let getInitState = function
    | tetro::nextTetros when nextTetros.Length = NUM_TETROS - 1 ->
        {
            tetro = {
                pos = INIT_TETRO_POS
                spinIndex = 0
                tetro = tetro
                nextTetros = nextTetros
            }
            board = Helper.initBoard ()
            status = Running
            scoring = getInitScoring()
        }
    | _ -> failwith $"Quantidade de tetrominós deve ser igual a {NUM_TETROS}"

