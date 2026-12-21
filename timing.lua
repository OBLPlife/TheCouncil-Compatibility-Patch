-- Optional startup extension. Never runs from a frame or input callback.
if not CouncilTimingGuard and type(pcall) == "function" then
    local ok, note = pcall(function()
        if type(package) ~= "table" or type(package.loadlib) ~= "function" then
            return "no Lua loader"
        end
        local lib = "./CouncilTiming.dll"
        local begin = package.loadlib(lib, "CouncilTimingBegin")
        local finish = package.loadlib(lib, "CouncilTimingEnd")
        if not begin or not finish then return "module unavailable" end
        local guard = true
        if type(newproxy) == "function" and type(getmetatable) == "function" then
            guard = newproxy(true)
            getmetatable(guard).__gc = finish
        end
        if not begin(true) then return "timer unavailable" end
        CouncilTimingGuard = guard
        return "1 ms active"
    end)
    if type(Print) == "function" then
        pcall(Print, "[CouncilTiming] " .. (ok and note or "startup skipped"))
    end
end
