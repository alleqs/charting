open System
open System.Threading.Tasks


let s1 = seq{
    let keyInfo = Console.ReadKey()
    let character = keyInfo.KeyChar 
    let str = $"{character}"
    yield async { return Some str }
}

let t1 =
    async {
        do! Async.Sleep 2000   
        printfn "opa"
        return Some "Tick 2" 
    }    

let t2 = 
    async {
        do! Async.Sleep 1000   
        // printfn "opa"
        return Some "Tick" 
    }    

  

seq {t2; t2}
|> Async.Choice
|> Async.RunSynchronously
|> function
    | Some (msg) -> 
        printfn $"msg: {msg}"
    | None -> 
        printfn "None: No Result"


// s1
// |> Async.Choice
// |> Async.RunSynchronously
// |> function
//     | Some (msg) -> 
//         printfn $"msg: {msg}"
//     | None -> 
//         printfn "None: No Result"        


// System.Console.ReadKey()
