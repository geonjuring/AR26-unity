using UnityEngine;
using TMPro;
using UnityEngine.Android;
using System.Collections;

public class GPSManager : MonoBehaviour
{
    public double targetLatitude = 34.9696;
    public double targetLongitude = 127.47651;
    public float minDistance = 10;
    public GameObject carPrefab;
    public Transform camTrans;

    public TextMeshProUGUI latitudeText;
    public TextMeshProUGUI longitudeText;
    public TextMeshProUGUI distanceText;
    float maxWaitTime = 10f;
    float waitTime = 0f;

    double latitude = 0;
    double longitude = 0;
    bool isGPSOn = false;
    bool isCarSpawned = false;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        StartCoroutine(GPS_On());
    }
    public IEnumerator GPS_On()
    {
        if(!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
        {
            Permission.RequestUserPermission(Permission.FineLocation);
            while(!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
            {
                yield return null;
            }
        }

        Input.location.Start();

        while(Input.location.status == LocationServiceStatus.Initializing && waitTime < maxWaitTime)
        {
            yield return new WaitForSeconds(1);
            waitTime += 1;
        }

        if(Input.location.status == LocationServiceStatus.Failed)
        {
            latitudeText.text = "GPS unable.";
            longitudeText.text = "GPS unable.";
        }
        else if(waitTime >= maxWaitTime)
        {
            latitudeText.text = "Waiting time expired.";
            longitudeText.text = "Waiting time expired.";
        }
        else
        {
            latitude = Input.location.lastData.latitude;
            longitude = Input.location.lastData.longitude;
            isGPSOn = true;

            latitudeText.text = "Lattitude : " + latitude.ToString("F6");
            longitudeText.text = "Longitude : " + longitude.ToString("F6");
        }

        yield break;
    }


    // Update is called once per frame
    void Update()
    {
        if (!isGPSOn) return;
        latitude = Input.location.lastData.latitude;
        longitude = Input.location.lastData.longitude;

        latitudeText.text = "Lattitude : " + latitude.ToString("F6");
        longitudeText.text = "Longitude : " + longitude.ToString("F6");

        CheckNSpawnCar();
    }

    void CheckNSpawnCar()
    {
        
        Vector3 offset = CalculateOffset(latitude, longitude, targetLatitude, targetLongitude);
        distanceText.text = "Distance : " + offset.magnitude;
        if (offset.magnitude > minDistance) return;
        if (isCarSpawned) return;

        Instantiate(carPrefab, camTrans.position + offset, camTrans.rotation);
        isCarSpawned = true;
    }

    Vector3 CalculateOffset(
       double lat1,
       double lon1,
       double lat2,
       double lon2)
    {
        // 위도 1도 ≈ 111320m
        double latMeter = (targetLatitude - latitude) * 111320.0;

        // 경도는 위도에 따라 달라짐
        double lonMeter =
            (targetLongitude - longitude) *
            (111320.0 * Mathf.Cos((float)latitude * Mathf.Deg2Rad));

        return new Vector3(
            (float)lonMeter, // X(East-West)
            0,
            (float)latMeter  // Z(North-South)
        );

        //return directionVec3.magnitude;
    }
}


