type Pos = int * int

[<RequireQualifiedAccessAttribute>]
type Action = 
    | Right
    | Left
    | Down
    | SpinCW
    | SpinACW
    | Pause
    | Quit

type Tetro = L | J | S | Z | O | T | I 

type Msg = 
    | Tick of Tetro list
    | KeyPressed of Action

type Status = Running | Paused | Quit | GameOver

type Cell = Wall | Piece of Tetro | Shadow of Tetro

type CellMap = Map<Pos, Cell> 

type TetroState = {
    pos: Pos 
    spinIndex: int
    tetro: Tetro
    nextTetros: Tetro list
}

type Scoring = {
    clears: int
    score: int
}

type Model = {
    tetro: TetroState
    board: CellMap
    status: Status
    scoring: Scoring
}    


type TetroMap = Map<Tetro, Pos array array>


type ViewParams = {
    tetro: Tetro
    nextTetro: Tetro
    shadowMap: CellMap
    pieceMap: CellMap
    board: CellMap
    status: Status
    level: int
    score: float
}




