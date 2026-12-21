-- Independent from timing and pad features. Native worker exits on Lua cleanup.
if not CouncilKeyboardGuard and type(pcall) == "function" then
    local ok, status = pcall(function()
        if type(package) ~= "table" or type(package.loadlib) ~= "function" then return "no loader" end
        local start = package.loadlib("./CouncilTiming.dll", "CouncilKeyboardBegin")
        local stop = package.loadlib("./CouncilTiming.dll", "CouncilKeyboardEnd")
        if not start or not stop then return "module unavailable" end
        local guard, meta = true, nil
        if type(newproxy) == "function" and type(getmetatable) == "function" then
            guard = newproxy(true)
            meta = getmetatable(guard)
        end
        if not start(true) then return "not started" end
        if meta then meta.__gc = stop end
        CouncilKeyboardGuard = guard
        return "focus listener started"
    end)
    if type(Print) == "function" then
        pcall(Print, "[CouncilKeyboard] " .. (ok and status or "unavailable"))
    end
end
