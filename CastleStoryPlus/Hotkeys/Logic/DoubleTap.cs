namespace CastleStoryPlus.Hotkeys;

// A slot's key pressed twice within a short time (a control group's second press moves the camera to it). Pure.
internal sealed class DoubleTap
{
	private int _slot = -1;

	private float _time = float.NegativeInfinity;

	// A press of this slot's key at this time; true when it is the second of a double tap. The third press starts a
	// new tap, not a second double.
	internal bool Tap(int slot, float now, float window)
	{
		bool second = slot == _slot && now - _time <= window && now >= _time;
		if (second)
		{
			_slot = -1;
			_time = float.NegativeInfinity;
		}
		else
		{
			_slot = slot;
			_time = now;
		}
		return second;
	}

	internal void Reset()
	{
		_slot = -1;
		_time = float.NegativeInfinity;
	}
}
