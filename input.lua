-- Installed alongside the timer, after user and control initialization.
-- No changes to camera math, button thresholds, selection or reconnection.
do
    local u = UserManager
    if u and not u.CouncilInputActive and type(u.HandleSwitchMode) == "function"
       and type(u.GetMainUserPadState) == "function" and type(u.CheckPadInputs) == "function"
       and platformManager and PlatformManager and platformManager:GetPlatform() == PlatformManager.PC then
        local stockSwitch = u.HandleSwitchMode
        local stockCheck = u.CheckPadInputs
        local stockMain = u.GetMainUserPadState
        local scanning = false
        local watched, count, any, context = {}, 0, false, nil
        local age, ticks = 0, 0
        local first = true

        -- Limit the fast path to automatic switching after a keyboard/mouse
        -- user has been picked. All other calls use the original handlers.
        function u:HandleSwitchMode()
            if self.hasPad or not self.mainUserPicked or not self.mainUserConnected
               or self.pickingMainUser or self.switchingMainUser or self.pickingStarted then
                context = nil
                return stockSwitch(self)
            end
            scanning = true
            stockSwitch(self)
            scanning = false
        end

        function u:CheckPadInputs()
            if not scanning then return stockCheck(self) end
            local dt = gameTimeManager and gameTimeManager.GetDeltaTimeNoPause
                       and gameTimeManager:GetDeltaTimeNoPause() or 0
            ticks = ticks + 1
            age = age + dt
            local all = context ~= self.pickingInputsState or dt <= 0 or age >= 0.040 or ticks >= 8
            if not all and not any then return false, -1 end
            local n = controlManager:GetNbGamePad()
            if n ~= count then all = true end
            if all then
                age, ticks, count, context = 0, 0, n, self.pickingInputsState
                if first and type(Print) == "function" then
                    first = false
                    pcall(Print, "[CouncilInput] Keyboard scan active")
                end
            end
            any = false
            for id = 0, n - 1 do
                if all or watched[id] then
                    local connected, state = controlManager:GetGamepadState(id)
                    watched[id] = connected
                    if connected then
                        any = true
                        local down = self:PadHasPickingInput(state)
                        if down and self.pickingInputsState.Pad[id] == false then
                            context = nil
                            return true, id
                        end
                        self.pickingInputsState.Pad[id] = down
                    end
                end
            end
            return false, -1
        end

        function u:GetMainUserPadState()
            -- -1 can resolve to a real device in some mappings. Only skip
            -- the lookup after verifying that every enumerated slot is empty.
            if context and context == self.pickingInputsState and not any
               and self.mainUserPadConnected and not self.hasPad and self.mainUserPicked
               and platformManager:GetMainUserPadId() == -1 then
                return false, nil
            end
            return stockMain(self)
        end
        u.CouncilInputActive = true
        if type(Print) == "function" then pcall(Print, "[CouncilInput] Adaptive scan ready") end
    end
end
