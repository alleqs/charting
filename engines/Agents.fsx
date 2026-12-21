type AgentMsg<'Msg, 'Model> = 
    | FetchState of AsyncReplyChannel<'Model> 
    | Msg of 'Msg

let getAgent update initState = 
    MailboxProcessor<AgentMsg<'Msg, 'Model>>.Start(fun inbox ->
        let rec loop state =
            async {
                let! msg = inbox.Receive () 
                match msg with
                | FetchState rc -> 
                    rc.Reply state
                    return! loop state
                | Msg msg -> return! loop <| update msg state
            }
        loop initState)

type SyncAgentMsg<'Msg, 'Model, 'a> = 
    | SyncFetchState of AsyncReplyChannel<'Model> 
    | SyncMsg of 'Msg * AsyncReplyChannel<'a> 

let getSyncAgent update initState (selector: 'Model -> 'a) = 
    MailboxProcessor<SyncAgentMsg<'Msg, 'Model, 'a>>.Start(fun inbox ->
        let rec loop state =
            async {
                let! msg = inbox.Receive () 
                match msg with
                | SyncFetchState rc -> 
                    rc.Reply state
                    return! loop state
                | SyncMsg (msg, rc) -> 
                    let state = update msg state
                    let selected = selector state
                    rc.Reply selected
                    return! loop state
            }
        loop initState)        
    