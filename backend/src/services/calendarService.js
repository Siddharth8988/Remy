const { google } = require('googleapis');
const oauth2Client = require('../config/googleAuth');

const calendarService = {
  // Fetch primary calendar events starting from the current date
  getUpcomingEvents: async (tokens) => {
    try {
      // Configure local instances with tokens dynamically per request
      const authInstance = new google.auth.OAuth2();
      authInstance.setCredentials(tokens);

      const calendar = google.calendar({ version: 'v3', auth: authInstance });
      
      const response = await calendar.events.list({
        calendarId: 'primary',
        timeMin: new Date().toISOString(),
        maxResults: 20,
        singleEvents: true,
        orderBy: 'startTime',
      });

      console.log(`[REMY Calendar] Successfully retrieved ${response.data.items.length} calendar entries.`);
      return response.data.items;
    } catch (error) {
      console.error('[REMY Calendar Error] Fetching events failed:', error.message);
      throw error;
    }
  }
};

module.exports = calendarService;
