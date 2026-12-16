using UnityEngine;

public class EditorFPSLimiter : MonoBehaviour
{

#if UNITY_EDITOR
	private void Start()
	{
		QualitySettings.vSyncCount = 0;
	}

	// Update is called once per frame
	void Update()
	{
		if (Input.GetKeyDown(KeyCode.Alpha1))
			Application.targetFrameRate = 999;
		if (Input.GetKeyDown(KeyCode.Alpha2))
			Application.targetFrameRate = 30;
		if (Input.GetKeyDown(KeyCode.Alpha3))
			Application.targetFrameRate = 20;
		if (Input.GetKeyDown(KeyCode.Alpha4))
			Application.targetFrameRate = 10;


	}
	#endif
}
