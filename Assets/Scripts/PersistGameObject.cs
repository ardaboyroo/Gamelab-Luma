using UnityEngine;

public class PersistGameObject : MonoBehaviour
{
	private static PersistGameObject _instance;

	private void Awake()
	{
		if (_instance)
		{
			Destroy(gameObject);
		}
		else
		{
			_instance = this;
			DontDestroyOnLoad(gameObject);
		}
	}
}
