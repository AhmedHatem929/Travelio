// Legacy storage helper re-export. Prefer src/services/storage/storageService.js.
export {
  readStorage as loadJson,
  removeStorage,
  STORAGE_KEYS as KEYS,
  writeStorage as saveJson,
} from "../services/storage/storageService.js";
