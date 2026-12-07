# NotEnoughMadness

**NotEnoughMadness** adds variety to Railroader freight traffic by randomly redirecting cars and their loads to new
industry destinations. It also provides an automated interchange reloader for ordering, processing, and redirecting cars.

## Randomized freight destinations

When a car would be waybilled to an interchange, the mod collects current inbound industry orders and shuffles them.
It redirects the car to a matching order for its car type and existing load (or an empty-car order if the car is empty).
If no eligible order can be used, the game's normal interchange routing applies. This changes freight destinations;
it does not physically move industries or their stored contents.

## Interchange reloader

The optional Interchange Reloader industry component performs several key functions:

1. **Car Ordering**: The component automatically orders cars to be delivered to itself. It can order both empty cars
   and cars carrying specific loads defined in the configuration.
2. **Processing (Unloading/Reloading)**: When a car arrives at the interchange reloader (specifically on the defined
   `trackSpans`), the mod waits for a randomized duration between `minCarTime` and `maxCarTime`, scaled by the industry contract percentage.
3. **Redirection (Waybilling)**:
    * **Local Delivery**: The mod shuffles current inbound industry orders and selects one matching the car type and,
      for loaded orders, the car's load capacity. It fills or empties the car as required and creates a waybill to the destination.
    * **External Routing**: If no local demand is found, the mod will either restock the car with one of the configured
      `loads` and send it away loaded, or send it away empty.

## Configuration

The Interchange Reloader is configured as a component within an industry in your mod track file.

### Component Properties

| Property        | Type     | Description                                                                               | Default |
|:----------------|:---------|:------------------------------------------------------------------------------------------|:--------|
| `type`          | `string` | Must be `InterchangeReloader.Ops.InterchangeReloader`.                                    | -       |
| `carTypeFilter` | `string` | Comma-separated list of car types this interchange handles (e.g., `RS,XM,FM`).            | -       |
| `loads`         | `array`  | A list of load IDs that the interchange can order or use to restock cars.                 | `[]`    |
| `maxCars`       | `int`    | The target number of cars on order for the interchange.                                    | `12`    |
| `minCarTime`    | `float`  | Minimum hours a car must stay at the interchange before being reassigned.                 | `2.0`   |
| `maxCarTime`    | `float`  | Maximum hours a car must stay at the interchange before being reassigned.                 | `6.0`   |
| `trackSpans`    | `array`  | List of track span names where cars are considered "at the interchange".                  | -       |
| `sharedStorage` | `bool`   | Whether the industry uses shared storage mechanics.                                       | `false` |

## Example Configuration

Below is an example of how to define an Interchange Reloader in your mod track file:

```json
{
  "industries": {
    "gerabronn-bvrl": {
      "name": "Gerabronn Bundesvorratslager",
      "position":[-10092.4063,470.773254,13239.249],
      "usesContract": true,
      "trackSpans": {
        "gerabronn-bvrl1": [
          "Slrmvva3r|a|2.971445",
          "Slrmvva3r|b|6.042618"
        ],
        "gerabronn-bvrl2": [
          "Slrmvb1qa|a|2.511402",
          "Slrmvb1qa|b|3.942642"
        ]
      },
      "components": {
        "gerabronn-bvrl": {
          "kind": "InterchangeReloader",
          "loads": ["rr/boxcar-generic", "scold/soap", "rr/farming-machinery", "scold/milk-bottled", "scold/electronic-components", "scold/sacks"],
          "name": "Gerabronn Bundesvorratslager",
          "minCarTime": 8.0,
          "maxCarTime": 36.0,
          "maxCars": 10,
          "trackSpans": [
            "gerabronn-bvrl2",
            "gerabronn-bvrl1"
          ],
          "carTypeFilter": "XM"
        }
      }
    }
  }
}
```