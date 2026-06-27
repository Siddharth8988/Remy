const { GoogleGenAI } = require('@google/generative-ai');
require('dotenv').config();

let aiModel;

try {
  if (!process.env.GEMINI_API_KEY || process.env.GEMINI_API_KEY === 'YOUR_GEMINI_KEY') {
    throw new Error('Valid GEMINI_API_KEY missing in environmental configuration');
  }
  
  // Initialize the Google Gen AI client with the API key
  const ai = new GoogleGenAI({ apiKey: process.env.GEMINI_API_KEY });
  // We use gemini-2.5-flash as the standard efficient model for text processing
  aiModel = ai.models.get('gemini-2.5-flash');
  console.log('[REMY] Gemini AI Core Service Configured');
} catch (error) {
  console.error('[REMY] Gemini Core Init Error:', error.message);
}

module.exports = aiModel;
