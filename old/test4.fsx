// #r "nuget: Plotly.NET, 5.0.0"
// #load "../Constants.fsx"
// #load "../GnuplotDisplay.fsx"

// open Plotly.NET
// open System
// open Constants
// open GnuplotDisplay

// type Pos = int * int


// // Convert Array2D to a sequence of rows
// let toSeq (matrix: int array2d) = 
//     seq { for r in 0 .. Array2D.length1 matrix - 1 -> matrix[r, *] }


// // let render matrix = 
// //     Chart.Heatmap(zData = toSeq matrix, ShowScale = false, ShowLegend = false, Transpose = true, ReverseYAxis = true)
// //     |> Chart.withLayout(
// //             Layout.init(
// //                 Width = 600, 
// //                 Height = 1000
// //             )
// //         )
// //     |> Chart.show   

// // let render2 (pos: Pos) = 
// //     let matrix =  Array2D.init 10 20 (fun i j -> if (i, j) = pos then 1 else 0)
// //     Chart.Heatmap(zData = toSeq matrix, ShowScale = false, ShowLegend = false, Transpose = true, ReverseYAxis = true)
// //     |> Chart.withLayout(
// //             Layout.init(
// //                 Width = 600, 
// //                 Height = 1000
// //             )
// //         )
// //     |> Chart.show     

// let currPos = 4, 0
// // let matrix = Array2D.zeroCreate<int> 10 20 
// // matrix[fst currPos, snd currPos] <- 1
// // render matrix
// // render2 currPos

// let rec loop (currPos::_ : Pos list) =
//     // Pass 'true' to hide the pressed key from the console
//     render [|currPos|] Set.empty    
//     let keyInfo = Console.ReadKey(true) 
//     let x, y = currPos
//     let currPos = 
//         match keyInfo.Key with
//         | ConsoleKey.UpArrow    -> 
//             // printfn "Up arrow pressed"
//             x, y
//         | ConsoleKey.DownArrow  -> 
//             // printfn "Down arrow pressed"
//             x, y + 1
//         | ConsoleKey.LeftArrow  -> 
//             // printfn "Left arrow pressed"
//             x - 1, y
//         | ConsoleKey.RightArrow -> 
//             // printfn "Right arrow pressed"
//             x + 1, y
//         | ConsoleKey.Escape     -> 
//             printfn "Exiting..."
//             x, y
//         | _                     -> 
//             printfn "You pressed: %c" keyInfo.KeyChar
//             x, y
    
//     // Loop continuously until the Escape key is pressed
//     if keyInfo.Key <> ConsoleKey.Escape then loop [currPos]

// loop <| currPos::[]


// // let heat1 = Chart.Heatmap(zData = toSeq matrix, ShowScale = false, ShowLegend = false, Transpose = true, ReverseYAxis = true)
// // heat1 
// //     |> Chart.withLayout(
// //         Layout.init(
// //             Width = 600, 
// //             Height = 1000
// //         )
// //     )
// // |> Chart.show    





// type Message =
//     | Increment of int
//     | FetchState of string *  AsyncReplyChannel<int>  // Channel used to send a response back

// let counterAgent = MailboxProcessor<Message>.Start(fun inbox ->
//     let rec loop currentCount =
//         async {
//             let! msg = inbox.Receive() // Safely wait for a message
//             match msg with
//             | Increment value -> 
//                 return! loop (currentCount + value)
//             | FetchState (_, replyChannel) -> 
//                 replyChannel.Reply(currentCount) // Respond to sender
//                 return! loop currentCount
//         }
//     loop 0)

// // Communicating with the agent from a task
// task {
//     counterAgent.Post <| Increment 5
//     counterAgent.Post <| Increment 10
//     let! current = counterAgent.PostAndAsyncReply (fun rc -> FetchState ("", rc)) |> Async.StartAsTask
//     printfn $"Current Count: {current}" // Outputs: 15
// }







