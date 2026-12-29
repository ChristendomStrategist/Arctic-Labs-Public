# Type To Continue Access: lets speech be heard while a walking key is held.
#
# Windows repeats a held key about thirty times a second, and NVDA stops talking at each repeat,
# so nothing said while W is held could be heard. While Type To Continue is in front, the keys
# used for walking and typing no longer stop speech. They still reach the game as always.
# The mod itself cuts old speech off when it has something newer to say; Control silences as usual.

import ctypes
from ctypes import wintypes

import appModuleHandler
import globalPluginHandler
import globalVars
import inputCore
from keyboardHandler import KeyboardInputGesture
from logHandler import log

GAME = "type to continue"
# The mod looks for this name to know that the add-on is running.
MARK = "TypeToContinueAccess.NVDA"

user32 = ctypes.WinDLL("user32")
user32.GetForegroundWindow.restype = wintypes.HWND
user32.GetWindowThreadProcessId.argtypes = (wintypes.HWND, ctypes.POINTER(wintypes.DWORD))
kernel32 = ctypes.WinDLL("kernel32")
kernel32.CreateMutexW.argtypes = (ctypes.c_void_p, wintypes.BOOL, wintypes.LPCWSTR)
kernel32.CreateMutexW.restype = wintypes.HANDLE
kernel32.CloseHandle.argtypes = (wintypes.HANDLE,)


def isGameKey(vk):
	"""Letters, Space and the arrows."""
	return 0x41 <= vk <= 0x5A or vk == 0x20 or 0x25 <= vk <= 0x28


class GlobalPlugin(globalPluginHandler.GlobalPlugin):
	def __init__(self):
		super().__init__()
		self._pid = 0
		self._isGame = False
		self._mark = None
		if globalVars.appArgs.secure:
			return
		self._mark = kernel32.CreateMutexW(None, False, MARK)
		inputCore.decide_executeGesture.register(self.keepTalking)

	def terminate(self):
		inputCore.decide_executeGesture.unregister(self.keepTalking)
		if self._mark:
			kernel32.CloseHandle(self._mark)
			self._mark = None
		super().terminate()

	def _gameInFront(self):
		pid = wintypes.DWORD()
		user32.GetWindowThreadProcessId(user32.GetForegroundWindow(), ctypes.byref(pid))
		if pid.value != self._pid:
			self._isGame = appModuleHandler.getAppNameFromProcessID(pid.value) == GAME
			self._pid = pid.value
		return self._isGame

	def keepTalking(self, gesture):
		# Runs on NVDA's keyboard thread for every key: no NVDA objects may be touched here,
		# and the answer is always True, since the key itself is never held back.
		try:
			if (
				isinstance(gesture, KeyboardInputGesture)
				and isGameKey(gesture.vkCode)
				and not gesture.modifiers
				and self._gameInFront()
			):
				gesture.speechEffectWhenExecuted = None
		except Exception:
			log.error("Type To Continue Access", exc_info=True)
		return True
