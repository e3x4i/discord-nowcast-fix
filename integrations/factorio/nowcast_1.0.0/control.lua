script.on_nth_tick(240, function()
    -- Only a single-player game belongs to this local computer.
    if game.is_multiplayer() then return end
    local player = game.get_player(1)
    if not player or not player.connected then return end
    local research = player.force.current_research
    local status = {Title="Factorio", State=player.surface.name .. (research and " · " .. research.name or "")}
    helpers.write_file("nowcast.json", helpers.table_to_json(status), false, 1)
end)
