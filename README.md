# Name Classifier API - Backend Stage 0

## Endpoint
**GET** `/api/classify?name={name}`

## Features
- Integrates with Genderize.io API
- Proper validation (400/422)
- Confidence calculation
- Handles edge cases
- CORS enabled (`*`)
- Fast & reliable

## Test Examples
- Success: `/api/classify?name=john`
- Missing name: `/api/classify`
- No prediction: try uncommon name

Live URL: https://your-app...