local mp = require 'mp'
local root = __ROOT_JSON__
local package_dir = root .. '/AnimeJaNai/mpv-upscale-2x_animejanai-v3.12.5'
local function pathopt(name, path) return name .. '=%' .. #path .. '%' .. path end
local base_vf = '@aji:animejanai:' .. pathopt('lib', package_dir .. '/animejanai/inference/aji.dll') .. ':' .. pathopt('conf', package_dir .. '/animejanai/animejanai.conf') .. ':' .. pathopt('model-dir', package_dir .. '/animejanai/onnx') .. ':' .. pathopt('rife-model-dir', package_dir .. '/animejanai/rife') .. ':' .. pathopt('trtexec', package_dir .. '/runtime/packs/trt-runtime/11.4.0.106-cuda13.4/trtexec.exe') .. ':' .. pathopt('stats', root .. '/test/currentanimejanai.log') .. ':slot=2'
local mode_names = {'ANIME', 'NVIDIA VSR', 'RIFE', 'SEM EFEITOS'}
local mode = 1
local fps_index = 4
local fps_names = {'original', '48', '72', '120'}
local anime_slots = {4, 1, 3, 2}
local rife_slots = {0, 5, 6, 7}
local active = false
local overlay_enabled = true
local switching = false
local live_frames, live_fps, last_frame_pos = 0, nil, nil
local last_sample_time = mp.get_time()
local prev_drops = mp.get_property_number('frame-drop-count', 0)
local overlay = mp.create_osd_overlay('ass-events')
overlay.res_x = 1280
overlay.res_y = 720
local state_file = root .. '/player-mode.txt'
local overlay_file = root .. '/overlay-enabled.txt'
do local f = io.open(overlay_file, 'r'); if f then overlay_enabled = (f:read('*a') or ''):match('^1') ~= nil; f:close() end end

local function save_state()
  local f = io.open(state_file, 'w')
  if f then f:write(mode, ',', fps_index); f:close() end
end
do
  local f = io.open(state_file, 'r')
  if f then
    local text = f:read('*a') or ''
    f:close()
    local m, fps = text:match('^(%d+),(%d+)')
    mode = math.max(1, math.min(4, tonumber(m) or 1))
    fps_index = math.max(1, math.min(4, tonumber(fps) or 4))
  end
end

local function nvidia_vf()
  local w = mp.get_property_number('video-params/w', 0)
  local h = mp.get_property_number('video-params/h', 0)
  local scale = 1.5
  if w > 0 and h > 0 then scale = math.max(1, math.min(2, 1920 / w, 1080 / h)) end
  return string.format('d3d11vpp=scaling-mode=nvidia:scale=%.2f', scale), scale
end
local function target_vf()
  if mode == 4 then return '' end
  if mode == 2 then return nvidia_vf() end
  local slot = (mode == 1 and anime_slots or rife_slots)[fps_index]
  if slot == 0 then return '' end
  return (base_vf:gsub(':slot=%d+', ':slot=' .. slot))
end
local function matches(current, target)
  if target == '' then return current == '' end
  if mode == 2 then return current:find('d3d11vpp', 1, true) ~= nil and current:find('scaling-mode=nvidia', 1, true) ~= nil end
  local slot = (mode == 1 and anime_slots or rife_slots)[fps_index]
  return current:find('@aji:animejanai', 1, true) ~= nil and current:find(':slot=' .. slot, 1, true) ~= nil
end
local function ensure_filter()
  if not active or switching then return end
  local target = target_vf()
  local current = mp.get_property('vf', '')
  if not matches(current, target) then
    mp.set_property('vf', target)
    mp.msg.info('Stremio mode applied: ' .. mode_names[mode] .. ' / ' .. fps_names[fps_index])
  end
end
mp.observe_property('time-pos', 'number', function(_, value)
  if not active or not value or mp.get_property_bool('pause', false) or mp.get_property_bool('seeking', false) then return end
  if value ~= last_frame_pos then
    live_frames = live_frames + 1
    last_frame_pos = value
  end
end)

local function sample_live_fps()
  local now = mp.get_time()
  local seconds = now - last_sample_time
  if seconds < 0.75 then return end
  local drops = mp.get_property_number('frame-drop-count', 0)
  local dropped_now = math.max(0, drops - prev_drops)
  prev_drops = drops
  if mp.get_property_bool('pause', false) or mp.get_property_bool('seeking', false) then
    live_fps = nil
  else
    live_fps = math.max(0, live_frames - dropped_now) / seconds
  end
  live_frames = 0
  last_sample_time = now
end
local function display()
  if not active then return end
  if not overlay_enabled then overlay.data = ''; overlay:update(); return end
  local source = mp.get_property_number('container-fps', 0)
  local result = mp.get_property_number('estimated-vf-fps', 0)
  local label
  if mode == 4 then
    label = string.format('SEM EFEITOS | ~%.0f fps exibidos', live_fps or 0)
  elseif mode == 2 then
    local _, scale = nvidia_vf()
    label = string.format('NVIDIA VSR %.2fx | ~%.0f fps exibidos', scale, live_fps or 0)
  else
    label = string.format('%s | ~%.0f exibidos / %s selecionados', mode_names[mode], live_fps or 0, fps_names[fps_index])
  end
  overlay.data = '{\\an9\\fs20\\bord2\\shad0\\pos(1255,20)}' .. label
  overlay:update()
  mp.msg.info('MODE OSD: ' .. label)
end
local function switch_to(new_mode, new_fps)
  mode = new_mode
  fps_index = (new_mode == 2 or new_mode == 4) and 1 or new_fps
  save_state()
  if active then
    switching = true
    mp.set_property('vf', '')
    mp.set_property('hwdec', mode == 4 and 'auto' or (mode == 2 and 'd3d11va' or 'nvdec'))
    mp.add_timeout(0.40, function()
      switching = false
      ensure_filter()
      display()
    end)
  end
end

local function poll_external_hotkeys()
  local f = io.open(state_file, 'r')
  if not f then return end
  local text = f:read('*a') or ''
  f:close()
  local m, fps = text:match('^(%d+),(%d+)')
  m = tonumber(m)
  fps = tonumber(fps)
  if m and fps and m >= 1 and m <= 4 and fps >= 1 and fps <= 4 and (m ~= mode or fps ~= fps_index) then
    switch_to(m, fps)
  end
  local o = io.open(overlay_file, 'r')
  if o then
    local visible = (o:read('*a') or ''):match('^1') ~= nil
    o:close()
    if visible ~= overlay_enabled then
      overlay_enabled = visible
      if visible then display() else overlay.data = ''; overlay:update() end
    end
  end
end
mp.add_periodic_timer(0.25, poll_external_hotkeys)
mp.add_hook('on_load', 50, function()
  mp.set_property('hwdec', mode == 4 and 'auto' or (mode == 2 and 'd3d11va' or 'nvdec'))
end)
mp.register_event('file-loaded', function()
  active = true
  mp.add_timeout(0.12, ensure_filter)
  mp.add_timeout(0.8, ensure_filter)
  mp.add_timeout(1.0, display)
end)
mp.register_event('end-file', function()
  active = false
  overlay.data = ''
  overlay:update()
end)
mp.observe_property('vf', 'string', function()
  if active and not switching then mp.add_timeout(0.16, ensure_filter) end
end)
mp.add_periodic_timer(1, function()
  if active then sample_live_fps(); ensure_filter(); display() end
end)
mp.add_forced_key_binding('F8', 'rife-fps-cycle', function()
  if mode == 4 then return end
  local next_fps = (fps_index % 4) + 1
  switch_to(mode == 2 and 3 or mode, next_fps)
end)
mp.add_forced_key_binding('F9', 'rife-mode-cycle', function()
  switch_to((mode % 4) + 1, fps_index)
end)
mp.register_script_message('rife-control', function(action, value)
  if action == 'mode' then
    local new_mode = tonumber(value)
    if new_mode and new_mode >= 1 and new_mode <= 4 then switch_to(new_mode, fps_index) end
  elseif action == 'fps' then
    local new_fps = tonumber(value)
    if new_fps and new_fps >= 1 and new_fps <= 4 then switch_to(mode == 2 and 3 or mode, new_fps) end
  elseif action == 'overlay' then
    overlay_enabled = value == '1'
    local f = io.open(overlay_file, 'w')
    if f then f:write(overlay_enabled and '1' or '0'); f:close() end
    if not overlay_enabled then overlay.data = ''; overlay:update() else display() end
  end
end)
