#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

use std::{fs, io::{self, Write}, path::{Path, PathBuf}, sync::Mutex};
use tauri::{AppHandle, Manager, State};

#[derive(Default)]
struct FileLock(Mutex<()>);

fn atomic_write(path: &Path, bytes: &[u8]) -> io::Result<()> {
    let parent = path.parent().filter(|dir| !dir.as_os_str().is_empty())
        .ok_or_else(|| io::Error::new(io::ErrorKind::InvalidInput, "absolute path required"))?;
    let mut temporary = tempfile::NamedTempFile::new_in(parent)?;
    temporary.write_all(bytes)?;
    temporary.as_file().sync_all()?;
    temporary.persist(path).map_err(|error| error.error)?;
    Ok(())
}

fn backup_path(path: &Path) -> PathBuf {
    let mut backup = path.as_os_str().to_owned();
    backup.push(".bak");
    PathBuf::from(backup)
}

#[tauri::command]
fn read_local(path: PathBuf) -> Result<String, String> {
    fs::read_to_string(path).map_err(|error| error.to_string())
}

#[tauri::command]
fn write_local(path: PathBuf, contents: String, backup: bool, lock: State<'_, FileLock>) -> Result<(), String> {
    let _guard = lock.0.lock().map_err(|error| error.to_string())?;
    if !path.is_absolute() {
        return Err("절대 경로가 필요합니다.".into());
    }
    if backup {
        match fs::read(&path) {
            Ok(previous) => atomic_write(&backup_path(&path), &previous).map_err(|error| error.to_string())?,
            Err(error) if error.kind() == io::ErrorKind::NotFound => (),
            Err(error) => return Err(error.to_string()),
        }
    }
    atomic_write(&path, contents.as_bytes()).map_err(|error| error.to_string())
}

fn recovery_path(app: &AppHandle) -> Result<PathBuf, String> {
    app.path().app_local_data_dir().map(|dir| dir.join("recovery.json")).map_err(|error| error.to_string())
}

#[tauri::command]
fn recovery(app: AppHandle, contents: Option<String>, clear: bool, lock: State<'_, FileLock>) -> Result<Option<String>, String> {
    let _guard = lock.0.lock().map_err(|error| error.to_string())?;
    let path = recovery_path(&app)?;
    if clear {
        return match fs::remove_file(path) {
            Ok(()) => Ok(None),
            Err(error) if error.kind() == io::ErrorKind::NotFound => Ok(None),
            Err(error) => Err(error.to_string()),
        };
    }
    if let Some(text) = contents {
        let parent = path.parent().ok_or("앱 데이터 폴더를 찾을 수 없습니다.")?;
        fs::create_dir_all(parent).map_err(|error| error.to_string())?;
        atomic_write(&path, text.as_bytes()).map_err(|error| error.to_string())?;
        return Ok(None);
    }
    match fs::read_to_string(path) {
        Ok(text) => Ok(Some(text)),
        Err(error) if error.kind() == io::ErrorKind::NotFound => Ok(None),
        Err(error) => Err(error.to_string()),
    }
}

fn main() {
    tauri::Builder::default()
        .manage(FileLock::default())
        .plugin(tauri_plugin_dialog::init())
        .invoke_handler(tauri::generate_handler![read_local, write_local, recovery])
        .run(tauri::generate_context!())
        .expect("제작 의존성 플래너를 시작할 수 없습니다");
}
