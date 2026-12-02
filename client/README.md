# Document Management client

From this directory, run `npm ci` and `npm run dev`. Start the ASP.NET Core API with its `http` launch profile on port 5271 and configure its database and storage as required. Vite forwards `/api` to the local API. Copy `.env.example` to `.env.local` to change the target. Open the URL printed by Vite.

For a production build, run `npm run build` and serve `dist`. Route `/api` on the same origin to ASP.NET Core, or set `VITE_API_BASE_URL` at build time to an API origin that permits requests from the deployed client.

The client uploads one multipart `file` per request. Use Documents to search, sort, page, preview, download, or archive files, and use Archive to restore them. See the [repository README](../README.md) for database setup, storage configuration, and the complete API reference.

After cancelling an upload or losing the connection, server storage may have completed before the browser received confirmation. A manual retry sends a new upload.

Run `npm run lint`, `npm test`, and `npm run build` to verify the client.
