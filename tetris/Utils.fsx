let inline flip f x y = f y x

let mergeMaps (map1: Map<'a, 'b>) (map2: Map<'a, 'b>) = Map.fold (fun acc key value -> Map.add key value acc) map1 map2


let memoize f =
    let dict = System.Collections.Generic.Dictionary<_, _>();
    fun a b ->
        let exist, value = dict.TryGetValue <| (a, b)
        match exist with
        | true -> value
        | _ -> 
            let value = f a b
            dict.Add((a, b), value)
            value
