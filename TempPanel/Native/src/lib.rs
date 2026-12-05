#![no_std]

use core::{ffi::c_void, mem::size_of, ptr, slice};

const STREAM_CAPACITY: usize = 16;
const FRAME_CAPACITY: usize = 2048;
const NAME_CAPACITY: usize = 96;
const WINDOW_MS: f64 = 1000.0;
const FRESH_TICKS: i64 = 25_000_000;
const STALE_TICKS: i64 = 100_000_000;
const NO_COLUMN: i32 = -1;

#[no_mangle]
pub static _fltused: i32 = 0x9875;

#[no_mangle]
pub unsafe extern "C" fn memset(destination: *mut c_void, value: i32, count: usize) -> *mut c_void {
    let destination = destination.cast::<u8>();
    for index in 0..count {
        ptr::write_volatile(destination.add(index), value as u8);
    }
    destination.cast::<c_void>()
}

#[no_mangle]
pub unsafe extern "C" fn memcpy(destination: *mut c_void, source: *const c_void, count: usize) -> *mut c_void {
    let destination = destination.cast::<u8>();
    let source = source.cast::<u8>();
    for index in 0..count {
        let value = ptr::read_volatile(source.add(index));
        ptr::write_volatile(destination.add(index), value);
    }
    destination.cast::<c_void>()
}

#[repr(C)]
struct FrameStream {
    active: u32,
    process_id: u32,
    swap_chain: u64,
    latest_time_ms: f64,
    last_arrival_ticks: i64,
    head: u16,
    len: u16,
    name_len: u16,
    _padding: u16,
    name: [u16; NAME_CAPACITY],
    frames: [f64; FRAME_CAPACITY],
}

#[repr(C)]
struct CoreState {
    process_id_column: i32,
    application_column: i32,
    swap_chain_column: i32,
    timestamp_column: i32,
    own_process_id: i32,
    _padding: i32,
    streams: [FrameStream; STREAM_CAPACITY],
}

#[derive(Clone, Copy)]
struct Span {
    start: usize,
    end: usize,
}

#[panic_handler]
fn panic_handler(_: &core::panic::PanicInfo) -> ! {
    loop {
        core::hint::spin_loop();
    }
}

#[no_mangle]
pub extern "C" fn tp_core_size() -> usize {
    size_of::<CoreState>()
}

#[no_mangle]
pub unsafe extern "C" fn tp_core_init(memory: *mut u8, capacity: usize, process_id: i32) -> i32 {
    if memory.is_null() || capacity < size_of::<CoreState>() || process_id <= 0 {
        return -1;
    }
    ptr::write_bytes(memory, 0, size_of::<CoreState>());
    let state = &mut *(memory as *mut CoreState);
    state.process_id_column = NO_COLUMN;
    state.application_column = NO_COLUMN;
    state.swap_chain_column = NO_COLUMN;
    state.timestamp_column = NO_COLUMN;
    state.own_process_id = process_id;
    0
}

#[no_mangle]
pub unsafe extern "C" fn tp_core_process_line(
    memory: *mut u8,
    line: *const u16,
    length: usize,
    arrival_ticks: i64,
) -> i32 {
    if memory.is_null() || line.is_null() || length == 0 {
        return -1;
    }
    let state = &mut *(memory as *mut CoreState);
    let text = slice::from_raw_parts(line, length);

    if state.process_id_column == NO_COLUMN {
        read_header(state, text);
        return 0;
    }

    let mut pid_span = None;
    let mut app_span = None;
    let mut swap_span = None;
    let mut time_span = None;
    visit_fields(text, |index, start, end| {
        if index == state.process_id_column as usize {
            pid_span = Some(Span { start, end });
        } else if index == state.application_column as usize {
            app_span = Some(Span { start, end });
        } else if state.swap_chain_column >= 0 && index == state.swap_chain_column as usize {
            swap_span = Some(Span { start, end });
        } else if index == state.timestamp_column as usize {
            time_span = Some(Span { start, end });
        }
    });

    let pid = match pid_span.and_then(|span| parse_u32(text, span)) {
        Some(value) if value > 0 && value as i32 != state.own_process_id => value,
        _ => return 0,
    };
    let time_ms = match time_span.and_then(|span| parse_f64(text, span)) {
        Some(value) if value.is_finite() => value,
        _ => return 0,
    };
    let app = match app_span {
        Some(span) => span,
        None => return 0,
    };
    if is_system_process(text, app) {
        return 0;
    }
    let swap_chain = swap_span.map_or(0, |span| parse_address(text, span));
    let key_index = match find_stream(state, pid, swap_chain) {
        Some(index) => index,
        None => {
            let index = choose_slot(state, arrival_ticks);
            initialize_stream(&mut state.streams[index], pid, swap_chain, text, app);
            index
        }
    };
    let stream = &mut state.streams[key_index];
    if stream.len == 0 || time_ms > stream.latest_time_ms {
        stream.latest_time_ms = time_ms;
    }
    if time_ms < stream.latest_time_ms - WINDOW_MS {
        return 0;
    }
    while stream.len > 0 && stream.frames[stream.head as usize] < stream.latest_time_ms - WINDOW_MS {
        stream.head = ((stream.head as usize + 1) % FRAME_CAPACITY) as u16;
        stream.len -= 1;
    }
    if stream.len as usize == FRAME_CAPACITY {
        stream.head = ((stream.head as usize + 1) % FRAME_CAPACITY) as u16;
        stream.len -= 1;
    }
    let tail = (stream.head as usize + stream.len as usize) % FRAME_CAPACITY;
    stream.frames[tail] = time_ms;
    stream.len += 1;
    stream.last_arrival_ticks = arrival_ticks;

    if state.streams.iter().filter(|s| s.active != 0).count() > STREAM_CAPACITY - 2 {
        for candidate in state.streams.iter_mut() {
            if candidate.active != 0 && arrival_ticks - candidate.last_arrival_ticks > STALE_TICKS {
                candidate.active = 0;
                candidate.len = 0;
            }
        }
    }
    0
}

#[no_mangle]
pub unsafe extern "C" fn tp_core_read(
    memory: *mut u8,
    foreground_pid: i32,
    now_ticks: i64,
    name_buffer: *mut u16,
    name_capacity: usize,
    name_length: *mut i32,
) -> i32 {
    if memory.is_null() || name_buffer.is_null() || name_length.is_null() || name_capacity == 0 {
        return -1;
    }
    let state = &*(memory as *const CoreState);
    let mut selected: Option<&FrameStream> = None;
    for stream in state.streams.iter() {
        if stream.active == 0 || stream.len == 0 || now_ticks - stream.last_arrival_ticks > FRESH_TICKS {
            continue;
        }
        selected = match selected {
            None => Some(stream),
            Some(current) if preferred(stream, current, foreground_pid) => Some(stream),
            Some(current) => Some(current),
        };
    }
    let stream = match selected {
        Some(value) => value,
        None => {
            *name_length = 0;
            *name_buffer = 0;
            return 0;
        }
    };

    let count = core::cmp::min(stream.name_len as usize, name_capacity - 1);
    ptr::copy_nonoverlapping(stream.name.as_ptr(), name_buffer, count);
    *name_buffer.add(count) = 0;
    *name_length = count as i32;
    stream.len as i32
}

fn read_header(state: &mut CoreState, line: &[u16]) {
    let mut process_id = NO_COLUMN;
    let mut application = NO_COLUMN;
    let mut swap_chain = NO_COLUMN;
    let mut qpc_time = NO_COLUMN;
    let mut qpc_ms_time = NO_COLUMN;
    visit_fields(line, |index, start, end| {
        if field_equals(line, start, end, b"ProcessID") {
            process_id = index as i32;
        } else if field_equals(line, start, end, b"Application") {
            application = index as i32;
        } else if field_equals(line, start, end, b"SwapChainAddress") {
            swap_chain = index as i32;
        } else if field_equals(line, start, end, b"CPUStartQPCTime") {
            qpc_time = index as i32;
        } else if field_equals(line, start, end, b"CPUStartQPCTimeInMs") {
            qpc_ms_time = index as i32;
        }
    });
    let timestamp = if qpc_time >= 0 { qpc_time } else { qpc_ms_time };
    if process_id >= 0 && application >= 0 && timestamp >= 0 {
        state.process_id_column = process_id;
        state.application_column = application;
        state.swap_chain_column = swap_chain;
        state.timestamp_column = timestamp;
    }
}

fn visit_fields(line: &[u16], mut visitor: impl FnMut(usize, usize, usize)) {
    let mut start = 0;
    let mut index = 0;
    let mut quoted = false;
    let mut i = 0;
    while i < line.len() {
        let ch = line[i];
        if ch == b'"' as u16 {
            if quoted && i + 1 < line.len() && line[i + 1] == b'"' as u16 {
                i += 1;
            } else {
                quoted = !quoted;
            }
        } else if ch == b',' as u16 && !quoted {
            visitor(index, start, i);
            index += 1;
            start = i + 1;
        }
        i += 1;
    }
    visitor(index, start, line.len());
}

fn clean_span(line: &[u16], mut start: usize, mut end: usize) -> (usize, usize) {
    while start < end && (line[start] <= 0x20 || line[start] == 0xFEFF) {
        start += 1;
    }
    while end > start && line[end - 1] <= 0x20 {
        end -= 1;
    }
    if end > start + 1 && line[start] == b'"' as u16 && line[end - 1] == b'"' as u16 {
        start += 1;
        end -= 1;
    }
    (start, end)
}

fn field_equals(line: &[u16], start: usize, end: usize, expected: &[u8]) -> bool {
    let (start, end) = clean_span(line, start, end);
    if end - start != expected.len() {
        return false;
    }
    for index in 0..expected.len() {
        let value = line[start + index];
        if value > 0x7F || lower_ascii(value) != expected[index].to_ascii_lowercase() as u16 {
            return false;
        }
    }
    true
}

fn lower_ascii(value: u16) -> u16 {
    if value >= b'A' as u16 && value <= b'Z' as u16 {
        value + 32
    } else {
        value
    }
}

fn parse_u32(line: &[u16], span: Span) -> Option<u32> {
    let (start, end) = clean_span(line, span.start, span.end);
    if start == end {
        return None;
    }
    let mut value: u32 = 0;
    for ch in &line[start..end] {
        if *ch < b'0' as u16 || *ch > b'9' as u16 {
            return None;
        }
        value = value.checked_mul(10)?.checked_add((*ch - b'0' as u16) as u32)?;
    }
    Some(value)
}

fn parse_f64(line: &[u16], span: Span) -> Option<f64> {
    let (mut start, end) = clean_span(line, span.start, span.end);
    if start >= end {
        return None;
    }
    let mut negative = false;
    if line[start] == b'-' as u16 || line[start] == b'+' as u16 {
        negative = line[start] == b'-' as u16;
        start += 1;
    }
    let mut value = 0.0f64;
    let mut fraction = 0.1f64;
    let mut after_decimal = false;
    let mut exponent_mode = false;
    let mut exponent_negative = false;
    let mut exponent_sign_allowed = false;
    let mut exponent_has_digit = false;
    let mut exponent: i32 = 0;
    let mut saw_digit = false;
    for ch in &line[start..end] {
        match *ch {
            c if c >= b'0' as u16 && c <= b'9' as u16 => {
                let digit = (c - b'0' as u16) as f64;
                saw_digit = true;
                if exponent_mode {
                    exponent = exponent.saturating_mul(10).saturating_add(digit as i32).min(308);
                    exponent_sign_allowed = false;
                    exponent_has_digit = true;
                } else if after_decimal {
                    value += digit * fraction;
                    fraction *= 0.1;
                } else {
                    value = value * 10.0 + digit;
                }
            }
            c if c == b'.' as u16 && !after_decimal && !exponent_mode => after_decimal = true,
            c if (c == b'e' as u16 || c == b'E' as u16) && !exponent_mode && saw_digit => {
                exponent_mode = true;
                exponent_sign_allowed = true;
            }
            c if (c == b'-' as u16 || c == b'+' as u16) && exponent_sign_allowed => {
                exponent_negative = c == b'-' as u16;
                exponent_sign_allowed = false;
            }
            _ => return None,
        }
    }
    if !saw_digit || exponent_sign_allowed || (exponent_mode && !exponent_has_digit) {
        return None;
    }
    let mut n = 0;
    while n < exponent {
        value = if exponent_negative { value * 0.1 } else { value * 10.0 };
        n += 1;
    }
    if negative { value = -value; }
    if value.is_finite() { Some(value) } else { None }
}

fn parse_address(line: &[u16], span: Span) -> u64 {
    let (mut start, end) = clean_span(line, span.start, span.end);
    if start >= end {
        return 0;
    }
    let mut radix = 10u64;
    if end - start > 2 && line[start] == b'0' as u16 &&
        (line[start + 1] == b'x' as u16 || line[start + 1] == b'X' as u16) {
        start += 2;
        radix = 16;
    }
    let mut value = 0u64;
    let mut valid = start < end;
    for ch in &line[start..end] {
        let digit = if *ch >= b'0' as u16 && *ch <= b'9' as u16 {
            (*ch - b'0' as u16) as u64
        } else if radix == 16 && *ch >= b'a' as u16 && *ch <= b'f' as u16 {
            (*ch - b'a' as u16 + 10) as u64
        } else if radix == 16 && *ch >= b'A' as u16 && *ch <= b'F' as u16 {
            (*ch - b'A' as u16 + 10) as u64
        } else {
            valid = false;
            break;
        };
        if digit >= radix {
            valid = false;
            break;
        }
        value = match value.checked_mul(radix).and_then(|v| v.checked_add(digit)) {
            Some(v) => v,
            None => {
                valid = false;
                break;
            }
        };
    }
    if valid {
        return value;
    }
    let mut hash = 14695981039346656037u64;
    for ch in &line[start..end] {
        hash ^= *ch as u64;
        hash = hash.wrapping_mul(1099511628211);
    }
    hash
}

fn basename_span(line: &[u16], span: Span) -> (usize, usize) {
    let (start, end) = clean_span(line, span.start, span.end);
    let mut base = start;
    for index in start..end {
        if line[index] == b'\\' as u16 || line[index] == b'/' as u16 {
            base = index + 1;
        }
    }
    (base, end)
}

fn is_system_process(line: &[u16], span: Span) -> bool {
    let (start, end) = basename_span(line, span);
    field_equals(line, start, end, b"dwm.exe") ||
        field_equals(line, start, end, b"explorer.exe") ||
        field_equals(line, start, end, b"msedgewebview2.exe") ||
        field_equals(line, start, end, b"StartMenuExperienceHost.exe") ||
        field_equals(line, start, end, b"ShellExperienceHost.exe")
}

fn copy_process_name(line: &[u16], span: Span, output: &mut [u16; NAME_CAPACITY]) -> u16 {
    let (start, mut end) = basename_span(line, span);
    if end >= start + 4 &&
        lower_ascii(line[end - 4]) == b'.' as u16 &&
        lower_ascii(line[end - 3]) == b'e' as u16 &&
        lower_ascii(line[end - 2]) == b'x' as u16 &&
        lower_ascii(line[end - 1]) == b'e' as u16 {
        end -= 4;
    }
    let mut count = 0usize;
    let mut index = start;
    while index < end && count < NAME_CAPACITY {
        let ch = line[index];
        if ch == b'"' as u16 && index + 1 < end && line[index + 1] == b'"' as u16 {
            index += 1;
        }
        output[count] = ch;
        count += 1;
        index += 1;
    }
    count as u16
}

fn find_stream(state: &CoreState, process_id: u32, swap_chain: u64) -> Option<usize> {
    state.streams.iter().position(|s| {
        s.active != 0 && s.process_id == process_id && s.swap_chain == swap_chain
    })
}

fn choose_slot(state: &CoreState, now_ticks: i64) -> usize {
    let mut oldest_index = 0;
    let mut oldest_ticks = i64::MAX;
    for (index, stream) in state.streams.iter().enumerate() {
        if stream.active == 0 {
            return index;
        }
        let age = now_ticks - stream.last_arrival_ticks;
        if age > STALE_TICKS {
            return index;
        }
        if stream.last_arrival_ticks < oldest_ticks {
            oldest_ticks = stream.last_arrival_ticks;
            oldest_index = index;
        }
    }
    oldest_index
}

fn initialize_stream(stream: &mut FrameStream, process_id: u32, swap_chain: u64, line: &[u16], app: Span) {
    unsafe { ptr::write_bytes(stream as *mut FrameStream, 0, 1); }
    stream.active = 1;
    stream.process_id = process_id;
    stream.swap_chain = swap_chain;
    stream.name_len = copy_process_name(line, app, &mut stream.name);
}

fn preferred(candidate: &FrameStream, current: &FrameStream, foreground_pid: i32) -> bool {
    let candidate_foreground = candidate.process_id as i32 == foreground_pid;
    let current_foreground = current.process_id as i32 == foreground_pid;
    candidate_foreground > current_foreground ||
        (candidate_foreground == current_foreground &&
         (candidate.len > current.len ||
          (candidate.len == current.len && candidate.last_arrival_ticks > current.last_arrival_ticks)))
}
