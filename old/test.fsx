
open System
open System.Threading.Tasks

// let task () = 
//     async {
//         do! Async.Sleep(1000)
//         printfn "tick"
//     } |> Async.StartAsTask

// let getChar  = 
//     async {
//         let keyInfo = Console.ReadKey()
//         let character = keyInfo.KeyChar
//         return character
//     } |> Async.StartAsTask

let keyInfo = Console.ReadKey()
keyInfo.KeyChar
    
// printfn "A"

let a () = 
    async {
        printfn "B"
        do! Async.Sleep(1000)
        printfn "C"
        return "opa"
    } 

a() |> Async.StartImmediateAsTask
// async {
//     printfn "B"
//     do! Async.Sleep(1000)
//     printfn "C"
// } |> Async.StartImmediate

let f2 () = 
    async {
        let keyInfo = Console.ReadKey()
        let character = keyInfo.KeyChar 
        let str = $"{character}"
        return str
    }

let f3 ()     = 
    let keyInfo = Console.ReadKey()
    let character = keyInfo.KeyChar 
    let str = $"{character}"
    str

let rec f (tick: int) : Task<unit> =
    task {
        let! str = Task.Run f3
        printfn $"pressed: {str}"
        do! Task.Delay(1000)
        printfn "tick"
        return! f(tick)
    }

f(1000) |> Async.AwaitTask |> Async.RunSynchronously

// printfn "D"

open System

let rec loop () =
    // Pass 'true' to hide the pressed key from the console
    let keyInfo = Console.ReadKey(true) 
    
    match keyInfo.Key with
    | ConsoleKey.UpArrow    -> printfn "Up arrow pressed"
    | ConsoleKey.DownArrow  -> printfn "Down arrow pressed"
    | ConsoleKey.LeftArrow  -> printfn "Left arrow pressed"
    | ConsoleKey.RightArrow -> printfn "Right arrow pressed"
    | ConsoleKey.Escape     -> printfn "Exiting..."
    | _                     -> printfn "You pressed: %c" keyInfo.KeyChar
    
    // Loop continuously until the Escape key is pressed
    if keyInfo.Key <> ConsoleKey.Escape then loop ()

loop()    