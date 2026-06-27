const { google } = require('googleapis');

const gmailService = {
  // Scrape recent academic and notification emails to detect loose deadline dates
  getRecentDeadlines: async (tokens) => {
    try {
      const authInstance = new google.auth.OAuth2();
      authInstance.setCredentials(tokens);

      const gmail = google.gmail({ version: 'v1', auth: authInstance });
      
      // Query filters messages from the last 7 days targeting assignments or submissions
      const response = await gmail.users.messages.list({
        userId: 'me',
        maxResults: 15,
        q: 'after:' + Math.floor((Date.now() - 7 * 24 * 60 * 60 * 1000) / 1000) + ' (assignment OR deadline OR due OR submission)'
      });

      const messages = response.data.messages || [];
      console.log(`[REMY Gmail] Identified ${messages.length} potentially relevant raw emails.`);

      let extractedEmails = [];

      for (const msg of messages) {
        try {
          const detail = await gmail.users.messages.get({
            userId: 'me',
            id: msg.id,
            format: 'full'
          });

          const headers = detail.data.payload.headers;
          const subjectHeader = headers.find(h => h.name.toLowerCase() === 'subject');
          const subject = subjectHeader ? subjectHeader.value : 'No Subject';
          const snippet = detail.data.snippet || '';

          extractedEmails.push({
            id: msg.id,
            subject,
            snippet,
            internalDate: detail.data.internalDate
          });
        } catch (msgError) {
          console.error(`[REMY Gmail Message Error] Failed parsing item ${msg.id}:`, msgError.message);
        }
      }

      return extractedEmails;
    } catch (error) {
      console.error('[REMY Gmail Error] Scraper aggregation engine failed:', error.message);
      throw error;
    }
  }
};

module.exports = gmailService;
