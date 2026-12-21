open System
open System.Threading.Tasks

let t1 (delay: int) : Async<option<string>>  = 
    async {
        do! Async.Sleep delay   
        return Some "Tick"
    }

let t2 = 
    async {
        let keyInfo = Console.ReadKey()
        let character = keyInfo.KeyChar 
        let str = $"{character}"
        return Some str
    }


// [t1 3000; t2]
// |> Async.Choice
// |> Async.RunSynchronously
// |> function
//     | Some (msg) -> printfn $"msg: {msg}"
//     | None -> printfn "None: No Result"

let rec exec (l: Async<string option> array): unit  = 
    // Async. 
    l
    |> Async.Choice
    |> Async.RunSynchronously
    |> function
        | Some (msg) -> 
            printfn $"msg: {msg}"
            if msg = "Tick" then exec [|t2|] else exec [|t1 1000|]
        | None -> 
            printfn "None: No Result"
            exec l

exec([|t1 1000; t2|])        

// let a = [Some 1]

// let a = 
async {
    let! b =  Async.StartChild(
                    (async {
                        do! Async.Sleep(1000)
                        return "opa"
                    }),
                    millisecondsTimeout = 500) 
    printfn "ei ei"
    // do! Async.Sleep(5000)
    return! b
} |> Async.RunSynchronously

// printfn $"a: {a}"    
