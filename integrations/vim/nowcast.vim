if exists('g:nowcast_timer') || !exists('*timer_start') || !exists('*json_encode')
  finish
endif
function! s:Nowcast(timer) abort
  if empty(expand('%:t')) || &buftype !=# ''
    return
  endif
  let target = '__NOWCAST_VIM_PATH__/vim.json'
  let tmp = target . '.' . getpid() . '.tmp'
  let value = {'Title': expand('%:t'), 'State': &filetype . ' · ' . mode(), 'Updated': localtime()*1000}
  if writefile([iconv(json_encode(value), &encoding, 'utf-8')], tmp, 'b') == 0
    call rename(tmp, target)
  endif
endfunction
let g:nowcast_timer = timer_start(4000, function('<SID>Nowcast'), {'repeat': -1})
augroup nowcast_presence
  autocmd!
  autocmd BufEnter,BufWritePost * call <SID>Nowcast(0)
augroup END
