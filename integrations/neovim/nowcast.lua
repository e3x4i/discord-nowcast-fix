local M = {}
function M.setup()
  local bridge='__NOWCAST_BRIDGE__'
  local started=os.time()*1000
  local timer=vim.uv.new_timer()
  local function tick()
    local file=vim.api.nvim_buf_get_name(0)
    local modes={n='Просмотр',i='Редактирование',v='Выделение',V='Выделение',c='Команда',R='Замена'}
    local cwd=vim.fn.fnamemodify(vim.fn.getcwd(),':t')
    local state=table.concat({file~='' and vim.fn.fnamemodify(file,':t') or 'Новый файл',vim.bo.filetype,modes[vim.api.nvim_get_mode().mode] or 'Редактирование'},' · ')
    local target=bridge..'/neovim.json'
    pcall(function() vim.fn.mkdir(bridge,'p');vim.fn.writefile({vim.json.encode({Title=cwd,State=state,Updated=os.time()*1000,Started=started,Paused=false})},target..'.tmp');vim.uv.fs_rename(target..'.tmp',target) end)
  end
  timer:start(1000,5000,vim.schedule_wrap(tick))
  vim.api.nvim_create_autocmd('VimLeavePre',{once=true,callback=function() timer:stop();timer:close() end})
end
return M
